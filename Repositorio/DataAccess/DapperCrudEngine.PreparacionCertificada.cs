using Dapper;
using MiApp.Repository.Repositorio.DataAccess;
using System.Data.Common;
using System.Text.RegularExpressions;

namespace MiApp.Repository.DataAccess;

/// <summary>Expone la reclamacion y persistencia local conjunta de evidencias ya preparadas, sin transporte.</summary>
public interface IDapperPreparacionCertificada
{
    /// <summary>Reclama un Outbox y registra todas las evidencias o revierte el conjunto.</summary>
    /// <param name="reserva">Instantanea y alias del Outbox autorizado, sin auditoria SQL generica.</param>
    /// <param name="evidencias">Filas iniciales preparadas por el llamador en el mismo alias.</param>
    /// <param name="cancellationToken">Cancelacion que impide confirmar una preparacion incompleta.</param>
    /// <returns>Uno si se confirma, cero si otro proceso gano, o un fallo controlado sin envio.</returns>
    Task<QueryResult<int>> PrepararEvidenciasCertificadasAtomicoAsync(QueryOptions reserva,
        IReadOnlyList<QueryOptions> evidencias, CancellationToken cancellationToken = default);
}

public partial class DapperCrudEngine : IDapperPreparacionCertificada
{
    /// <summary>Serializa la preparacion con el estado/intento del Outbox y confirma sus evidencias en InnoDB.</summary>
    /// <param name="reserva">Filtros de la instantanea persistida y valores de reclamacion.</param>
    /// <param name="evidencias">Registros iniciales del mismo alias; no incluye resultados remotos.</param>
    /// <param name="cancellationToken">Cancelacion del llamador, propagada a SQL y commit.</param>
    /// <returns>Resultado con uno para ganador y cero para reserva perdida; fallo 409, 412 o 500 controlado.</returns>
    public async Task<QueryResult<int>> PrepararEvidenciasCertificadasAtomicoAsync(QueryOptions reserva,
        IReadOnlyList<QueryOptions> evidencias, CancellationToken cancellationToken = default)
    {
        try
        {
            cancellationToken.ThrowIfCancellationRequested();
            if (DBconexion.ProviderBsd() != "mysql" || reserva.TableName != "ra_email_outbox"
                || string.IsNullOrWhiteSpace(reserva.DefaultAlias) || evidencias.Count == 0
                || evidencias.Any(e => e.TableName != "ra_email_evidencia_certificada"
                    || e.DefaultAlias != reserva.DefaultAlias || e.ReglasValidacionCampo.Count == 0))
                return CrearFalloPreparacionCertificada(412);

            using var connection = await DBconexion.GetOpenConnectionAsync(reserva.DefaultAlias);
            if (connection is not DbConnection db) return CrearFalloPreparacionCertificada(412);
            var tables = await db.ExecuteScalarAsync<int>(new CommandDefinition(
                "SELECT COUNT(*) FROM information_schema.TABLES WHERE TABLE_SCHEMA=DATABASE() " +
                "AND TABLE_NAME IN ('ra_email_outbox','ra_email_evidencia_certificada','ra_email_idempotencia') AND ENGINE='InnoDB'",
                cancellationToken: cancellationToken));
            if (tables != 3) return CrearFalloPreparacionCertificada(412);

            await using var transaction = await db.BeginTransactionAsync(cancellationToken);
            var stage = "claim-certified-outbox";
            try
            {
                var values = reserva.ReglasValidacionCampo;
                var claimed = await db.ExecuteAsync(new CommandDefinition("""
                    UPDATE ra_email_outbox
                    SET estado_envio='ENVIANDO', intento=intento+1, last_attempt_at=@Ahora, updated_at=@Ahora
                    WHERE id_email_outbox=@Id AND estado=1 AND estado_envio=@Estado AND intento=@Intento
                      AND proveedor_envio='CERTIMAIL' AND tipo_envio='CERTIFICADO' AND requiere_certificado=1
                      AND BINARY message_id=BINARY @MessageId AND BINARY correlation_id=BINARY @CorrelationId
                      AND BINARY from_email=BINARY @FromEmail AND BINARY idempotency_key=BINARY @IdempotencyKey
                      AND cantidad_adjuntos=0 AND hash_manifiesto_adjuntos IS NULL
                      AND EXISTS (SELECT 1 FROM ra_email_idempotencia i
                          WHERE i.id_email_outbox=ra_email_outbox.id_email_outbox AND i.estado=1
                            AND BINARY i.idempotency_key=BINARY ra_email_outbox.idempotency_key
                            AND BINARY i.message_id=BINARY ra_email_outbox.message_id
                            AND BINARY i.correlation_id=BINARY ra_email_outbox.correlation_id)
                    """, new
                {
                    Id = values["id_email_outbox"], Estado = values["estado_envio"], Intento = values["intento"],
                    MessageId = values["message_id"], CorrelationId = values["correlation_id"],
                    FromEmail = values["from_email"], IdempotencyKey = values["idempotency_key"], Ahora = DateTime.UtcNow
                }, transaction, cancellationToken: cancellationToken));
                if (claimed != 1)
                {
                    await transaction.RollbackAsync(CancellationToken.None);
                    return new QueryResult<int> { Success = true, Data = new[] { 0 }, Message = "Reserva no obtenida." };
                }
                stage = "check-existing-certified-evidence";
                var existing = await db.ExecuteScalarAsync<int>(new CommandDefinition(
                    "SELECT COUNT(*) FROM ra_email_evidencia_certificada WHERE id_email_outbox=@Id OR BINARY message_id=BINARY @MessageId",
                    new { Id = values["id_email_outbox"], MessageId = values["message_id"] }, transaction,
                    cancellationToken: cancellationToken));
                if (existing != 0)
                {
                    await transaction.RollbackAsync(CancellationToken.None);
                    return CrearFalloPreparacionCertificada(409);
                }
                stage = "insert-certified-evidence";
                foreach (var evidence in evidencias)
                    await db.ExecuteAsync(new CommandDefinition(CrearInsercionEvidenciaPreparada(evidence),
                        evidence.ReglasValidacionCampo, transaction, cancellationToken: cancellationToken));
                stage = "commit-certified-preparation";
                cancellationToken.ThrowIfCancellationRequested();
                await transaction.CommitAsync(cancellationToken);
                return new QueryResult<int> { Success = true, Data = new[] { 1 },
                    TotalRecords = evidencias.Count + 1, Message = "Preparacion local confirmada." };
            }
            catch (Exception primary)
            {
                var diagnostic = new DatabaseOperationDiagnostics();
                diagnostic.Capture(stage, primary);
                try { await transaction.RollbackAsync(CancellationToken.None); }
                catch (Exception secondary) { diagnostic.CaptureSecondary("rollback-certified-preparation", secondary); }
                if (primary is OperationCanceledException) throw;
                return CrearFalloPreparacionCertificada(500, new DatabaseOperationDiagnosticException(diagnostic));
            }
        }
        catch (OperationCanceledException) { throw; }
        catch (Exception error) { return CrearFalloPreparacionCertificada(500, error); }
    }

    /// <summary>Construye exclusivamente una insercion parametrizada en la tabla de evidencias existente.</summary>
    /// <param name="evidencia">Columnas y valores preparados mediante QueryOptions.</param>
    /// <returns>SQL con nombres de columna validados; ningun valor se concatena en el texto.</returns>
    private static string CrearInsercionEvidenciaPreparada(QueryOptions evidencia)
    {
        var columns = evidencia.ReglasValidacionCampo.Keys.ToArray();
        if (columns.Any(c => !Regex.IsMatch(c, @"\A[a-z_][a-z0-9_]*\z")))
            throw new ArgumentException("EMAIL_CERTIFIED_COLUMNS_INVALID");
        return "INSERT INTO ra_email_evidencia_certificada (" + string.Join(",", columns.Select(c => "`" + c + "`"))
            + ") VALUES (" + string.Join(",", columns.Select(c => "@" + c)) + ")";
    }

    /// <summary>Conserva la causa interna y publica solo un diagnostico fijo sin informacion de SQL o conexion.</summary>
    /// <param name="codigo">Codigo interno de conflicto, esquema no soportado o fallo transaccional.</param>
    /// <param name="causa">Causa interna opcional que no se serializa en la respuesta publica.</param>
    /// <returns>Fallo controlado de preparacion, sin afirmar resultado de transporte.</returns>
    private static QueryResult<int> CrearFalloPreparacionCertificada(int codigo, Exception? causa = null)
        => new() { Success = false, ErrorCode = codigo, Cause = causa, Message = "No se confirmo la preparacion local certificada." };
}
