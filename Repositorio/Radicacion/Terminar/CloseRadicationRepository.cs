using System.Data;
using System.Text.Json;
using Dapper;
using MiApp.Models.Models.Radicacion.Terminar;
using MiApp.Repository.DataAccess;
using MiApp.Repository.Repositorio.DataAccess;
using MySql.Data.MySqlClient;

namespace MiApp.Repository.Repositorio.Radicacion.Terminar;

public interface ICloseRadicationRepository
{
    Task<CloseRadicationResult> CloseAsync(CloseRadicationCommand command,
        Func<RadicationCompletionPolicyRecord, bool> eligible, CancellationToken ct);
}

public sealed class CloseRadicationRepository(IDbConnectionFactory connections,
    IDapperCrudTransactionalEngine engine, CloseRadicationTopologyGate topology) : ICloseRadicationRepository
{
    public async Task<CloseRadicationResult> CloseAsync(CloseRadicationCommand command,
        Func<RadicationCompletionPolicyRecord, bool> eligible, CancellationToken ct)
    {
        var stage = "topology";
        IDbTransaction? transaction = null;
        IDbConnection? connection = null;
        try
        {
            if (!connections.GetAvailableAliases().Contains(command.Alias, StringComparer.OrdinalIgnoreCase))
                throw Failure(CloseRadicationFailureKind.AccessDenied, "authorization", "ALIAS_NOT_ALLOWED");
            if (!string.Equals(connections.ProviderBsd(), "mysql", StringComparison.OrdinalIgnoreCase))
                throw Failure(CloseRadicationFailureKind.AtomicityUnavailable, stage, "PROVIDER_UNSUPPORTED");
            ct.ThrowIfCancellationRequested();
            connection = await connections.GetOpenConnectionAsync(command.Alias);
            if (connection is not MySqlConnection)
                throw Failure(CloseRadicationFailureKind.AtomicityUnavailable, stage, "CONNECTION_UNSUPPORTED");
            transaction = connection.BeginTransaction(IsolationLevel.ReadCommitted);
            await topology.VerifyAsync(connection, transaction, ct);

            stage = "authorization";
            var owner = await connection.QuerySingleOrDefaultAsync<OwnerRow>(new CommandDefinition("""
                SELECT RELACION_ID_USUARIO_RADICACION RadicationUserId FROM remit_dest_interno
                WHERE id_Remit_Dest_Int=@UserId FOR UPDATE
                """, new { UserId = command.IdUsuarioGestion }, transaction, cancellationToken: ct));
            if (owner is null || owner.RadicationUserId <= 0)
                throw Failure(CloseRadicationFailureKind.AccessDenied, stage, "USER_RELATION_UNAVAILABLE");
            var state = await connection.QuerySingleOrDefaultAsync<RadicationCompletionPolicyRecord>(new CommandDefinition("""
                SELECT id_estado_radicado IdEstadoRadicado,id_usuario_radicado IdUsuarioRadicador,
                    system_plantilla_radicado_id_Plantilla IdPlantilla,
                    COALESCE(tipo_doc_entrante_id_Tipo_Doc_Entrante,0) IdTipoDocEntrante,estado Estado
                FROM ra_rad_estados_modulo_radicacion WHERE id_estado_radicado=@Id FOR UPDATE
                """, new { Id = command.IdEstadoRadicado }, transaction, cancellationToken: ct));
            if (state is null) throw Failure(CloseRadicationFailureKind.NotFound, stage, "STATE_NOT_FOUND");
            if (state.IdUsuarioRadicador != owner.RadicationUserId)
                throw Failure(CloseRadicationFailureKind.AccessDenied, stage, "OWNER_MISMATCH");

            stage = "idempotency";
            var previous = await connection.QuerySingleOrDefaultAsync<IntentRow>(new CommandDefinition("""
                SELECT payload_hash PayloadHash,estado Status,resultado_canonico CanonicalResult,id_cierre_auditoria AuditId
                FROM ra_cierre_radicacion_idempotencia WHERE id_estado_radicado=@IdEstadoRadicado
                  AND id_usuario_gestion=@IdUsuarioGestion AND operacion='CLOSE_RADICATION'
                  AND client_request_id=@ClientRequestId FOR UPDATE
                """, command, transaction, cancellationToken: ct));
            if (previous != null)
            {
                if (!string.Equals(previous.PayloadHash, command.PayloadHash, StringComparison.Ordinal))
                    throw Failure(CloseRadicationFailureKind.IdempotencyConflict, stage, "PAYLOAD_HASH_MISMATCH");
                if (previous.Status != "COMPLETED" || string.IsNullOrWhiteSpace(previous.CanonicalResult))
                    throw Failure(CloseRadicationFailureKind.ConcurrencyConflict, stage, "INTENT_NOT_COMPLETED");
                var replay = JsonSerializer.Deserialize<CloseRadicationResult>(previous.CanonicalResult);
                if (replay == null || replay.IdEstadoRadicado != command.IdEstadoRadicado || replay.AuditId != previous.AuditId
                    || replay.AuditId <= 0 || replay.PreviousState != 0 || replay.CurrentState != 2)
                    throw Failure(CloseRadicationFailureKind.Unexpected, stage, "CANONICAL_RESULT_INVALID");
                transaction.Rollback(); // Read-only replay, releases locks without new writes.
                return replay with { Replayed = true };
            }

            stage = "policy";
            if (state.Estado != 0)
                throw Failure(CloseRadicationFailureKind.ConcurrencyConflict, stage, "STATE_NOT_OPEN");
            var type = await connection.QuerySingleOrDefaultAsync<TypeRow>(new CommandDefinition("""
                SELECT system_plantilla_radicado_id_plantilla TemplateId,
                    util_tipo_modulo_envio Module,requiere_respuesta RequiresResponse
                FROM tipo_doc_entrante WHERE id_Tipo_Doc_Entrante=@Id FOR UPDATE
                """, new { Id = state.IdTipoDocEntrante }, transaction, cancellationToken: ct));
            if (type != null)
            { state.IdPlantillaTipoDocEntrante = type.TemplateId; state.UtilTipoModuloEnvio = type.Module; state.RequiereRespuesta = type.RequiresResponse; }
            if (!eligible(state)) throw Failure(CloseRadicationFailureKind.PolicyMismatch, stage, "CLOSE_POLICY_NOT_APPLICABLE");
            // Recheck after locking every authorization/configuration row and before reservation.
            stage = "topology";
            await topology.VerifyAsync(connection, transaction, ct);
            var now = new DateTime(DateTime.UtcNow.Ticks / TimeSpan.TicksPerSecond * TimeSpan.TicksPerSecond, DateTimeKind.Utc);
            stage = "reservation";
            var intent = await engine.InsertLongBeginTransV2Async(Insert(CloseRadicationTopologyGate.Intent, "id_cierre_idempotencia", new()
            {
                ["id_estado_radicado"] = command.IdEstadoRadicado, ["id_usuario_gestion"] = command.IdUsuarioGestion,
                ["operacion"] = "CLOSE_RADICATION", ["client_request_id"] = command.ClientRequestId,
                ["payload_hash"] = command.PayloadHash, ["estado"] = "RESERVED", ["fecha_creacion"] = now, ["fecha_actualizacion"] = now
            }), connection, transaction, ct);
            var intentId = RequireIdentity(intent, stage);

            stage = "update";
            var updated = await engine.UpdateExactBeginTransV2Async(new QueryOptions
            {
                TableName = CloseRadicationTopologyGate.State,
                Filters = new() { ["id_estado_radicado"] = command.IdEstadoRadicado, ["estado"] = 0,
                    ["id_usuario_radicado"] = owner.RadicationUserId, ["system_plantilla_radicado_id_Plantilla"] = state.IdPlantilla,
                    ["tipo_doc_entrante_id_Tipo_Doc_Entrante"] = state.IdTipoDocEntrante },
                UpdateValues = new() { ["estado"] = 2 }
            }, connection, transaction, ct);
            RequireResult(updated, stage);
            if (updated.TotalRecords != 1) throw Failure(CloseRadicationFailureKind.ConcurrencyConflict, stage, "CONDITIONAL_UPDATE_LOST");

            stage = "audit";
            var audit = await engine.InsertLongBeginTransV2Async(Insert(CloseRadicationTopologyGate.Audit, "id_cierre_auditoria", new()
            {
                ["id_cierre_idempotencia"] = intentId, ["id_estado_radicado"] = command.IdEstadoRadicado,
                ["estado_anterior"] = 0, ["estado_nuevo"] = 2, ["id_usuario_gestion"] = command.IdUsuarioGestion,
                ["id_usuario_radicacion"] = owner.RadicationUserId, ["operacion"] = "CLOSE_RADICATION",
                ["policy_version"] = command.PolicyVersion, ["request_id"] = command.RequestId,
                ["client_request_id"] = command.ClientRequestId, ["payload_hash"] = command.PayloadHash,
                ["codigo_resultado"] = "RADICATION_CLOSED", ["ip_transaccion"] = command.Ip, ["fecha_evento_utc"] = now
            }), connection, transaction, ct);
            var result = new CloseRadicationResult(command.IdEstadoRadicado, 0, 2, now, false, RequireIdentity(audit, stage));
            stage = "completion";
            var completed = await engine.UpdateExactBeginTransV2Async(new QueryOptions
            {
                TableName = CloseRadicationTopologyGate.Intent, Filters = new() { ["id_cierre_idempotencia"] = intentId, ["estado"] = "RESERVED" },
                UpdateValues = new() { ["estado"] = "COMPLETED", ["codigo_resultado"] = "RADICATION_CLOSED",
                    ["resultado_canonico"] = JsonSerializer.Serialize(result), ["id_cierre_auditoria"] = result.AuditId, ["fecha_actualizacion"] = now }
            }, connection, transaction, ct);
            RequireResult(completed, stage);
            if (completed.TotalRecords != 1) throw Failure(CloseRadicationFailureKind.ConcurrencyConflict, stage, "INTENT_COMPLETION_LOST");
            ct.ThrowIfCancellationRequested();
            stage = "commit"; transaction.Commit();
            return result;
        }
        catch (Exception ex)
        {
            var failure = ex as CloseRadicationException ?? Wrap(ex, stage);
            if (transaction != null) { try { transaction.Rollback(); } catch (Exception secondary) { failure.RollbackFailure = secondary; } }
            if (ex is OperationCanceledException && failure.RollbackFailure == null) throw;
            throw failure;
        }
        finally { transaction?.Dispose(); connection?.Dispose(); }
    }

    private static QueryOptions Insert(string table, string identity, Dictionary<string, object> values) => new()
    {
        TableName = table, IdentityColumn = identity, ReglasValidacionCampo = values,
        CampoParameterRegla = values.Keys.Select(name => new CampoParameterRegla { Nombre = name, CampoTipo = new CampoTipo { Tipo = "String" } }).ToList()
    };
    private static void RequireResult<T>(QueryResult<T> result, string stage)
    {
        if (result.Success) return;
        var cause = result.Cause ?? new InvalidOperationException(result.ErrorMessage);
        if (result.ErrorKind == DatabaseErrorKind.DuplicateKey)
            throw Failure(CloseRadicationFailureKind.ConcurrencyConflict, stage, "DUPLICATE_INTENT", cause);
        throw Wrap(cause, stage);
    }
    private static long RequireIdentity(QueryResult<long> result, string stage)
    {
        RequireResult(result, stage); var id = result.Data.SingleOrDefault();
        if (id <= 0 || result.TotalRecords != 1) throw Failure(CloseRadicationFailureKind.Unexpected, stage, "INSERT_IDENTITY_UNAVAILABLE");
        return id;
    }
    private static CloseRadicationException Wrap(Exception ex, string stage)
    {
        if (ex is MySqlException { Number: 1205 or 1213 or 1062 })
            return Failure(CloseRadicationFailureKind.ConcurrencyConflict, stage, "DATABASE_CONCURRENCY_CONFLICT", ex);
        var code = stage == "commit" ? "COMMIT_OUTCOME_UNKNOWN" : ex switch
        {
            MySqlException { Number: 1146 } => "DATABASE_TABLE_UNAVAILABLE",
            MySqlException { Number: 1054 } => "DATABASE_COLUMN_UNAVAILABLE",
            MySqlException { Number: 1044 or 1045 or 1142 or 1143 } => "DATABASE_PERMISSION_DENIED",
            _ => "DATABASE_OPERATION_FAILED"
        };
        return Failure(stage == "topology" ? CloseRadicationFailureKind.AtomicityUnavailable : CloseRadicationFailureKind.Unexpected,
            stage, code, ex);
    }
    private static CloseRadicationException Failure(CloseRadicationFailureKind kind, string stage, string code, Exception? cause = null) => new(kind, stage, code, cause);
    private sealed class OwnerRow { public int RadicationUserId { get; set; } }
    private sealed class TypeRow { public int TemplateId { get; set; } public int Module { get; set; } public int RequiresResponse { get; set; } }
    private sealed class IntentRow { public string PayloadHash { get; set; } = ""; public string Status { get; set; } = ""; public string? CanonicalResult { get; set; } public long? AuditId { get; set; } }
}
