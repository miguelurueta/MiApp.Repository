using System.Data;
using System.Text.Json;
using Dapper;
using MiApp.Models.Models.Workflow.Terminar;
using MySql.Data.MySqlClient;

namespace MiApp.Repository.Repositorio.Workflow.Terminar;

public sealed record WorkflowIdempotencyReservation(
    WorkflowIdempotencyResolution Resolution,
    long? RecordId,
    CompleteWorkflowTaskResult? CanonicalResult);

public sealed record WorkflowIdempotencyStoredRecord(
    long RecordId,
    WorkflowPayloadHash PayloadHash,
    WorkflowIdempotencyState State,
    CompleteWorkflowTaskResult? CanonicalResult);

public interface IWorkflowIdempotencyStore
{
    Task<long?> TryReserveAsync(
        WorkflowIdempotencyKey key,
        WorkflowPayloadHash payloadHash,
        WorkflowTransitionScope scope,
        CancellationToken cancellationToken);

    Task<WorkflowIdempotencyStoredRecord?> ReadForUpdateAsync(
        WorkflowIdempotencyKey key,
        WorkflowTransitionScope scope,
        CancellationToken cancellationToken);

    Task<int> CompleteAsync(
        long recordId,
        WorkflowPayloadHash payloadHash,
        long closedStateId,
        CompleteWorkflowTaskResult canonicalResult,
        WorkflowTransitionScope scope,
        CancellationToken cancellationToken);
}

public interface IWorkflowIdempotencyRepository
{
    Task<WorkflowIdempotencyReservation> ReserveAsync(
        WorkflowIdempotencyKey key,
        WorkflowPayloadHash payloadHash,
        WorkflowTransitionScope scope,
        CancellationToken cancellationToken);

    Task CompleteAsync(
        WorkflowIdempotencyReservation reservation,
        WorkflowPayloadHash payloadHash,
        long closedStateId,
        CompleteWorkflowTaskResult canonicalResult,
        WorkflowTransitionScope scope,
        CancellationToken cancellationToken);
}

/// <summary>
/// Coordinates the durable idempotency intent inside the caller's shared
/// transaction. A replay never invokes CompleteAsync and never creates a
/// second workflow transition.
/// </summary>
public sealed class WorkflowIdempotencyRepository : IWorkflowIdempotencyRepository
{
    private readonly IWorkflowIdempotencyStore _store;

    public WorkflowIdempotencyRepository(IWorkflowIdempotencyStore store)
    {
        _store = store;
    }

    public async Task<WorkflowIdempotencyReservation> ReserveAsync(
        WorkflowIdempotencyKey key,
        WorkflowPayloadHash payloadHash,
        WorkflowTransitionScope scope,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(key);
        ArgumentNullException.ThrowIfNull(payloadHash);
        ArgumentNullException.ThrowIfNull(scope);

        var recordId = await _store.TryReserveAsync(key, payloadHash, scope, cancellationToken)
            .ConfigureAwait(false);

        if (recordId.HasValue)
        {
            return new WorkflowIdempotencyReservation(
                WorkflowIdempotencyResolution.Proceed,
                recordId.Value,
                CanonicalResult: null);
        }

        var existing = await _store.ReadForUpdateAsync(key, scope, cancellationToken)
            .ConfigureAwait(false);

        if (existing is null)
        {
            throw new InvalidOperationException(
                "The idempotency duplicate was not available for the transaction lock.");
        }

        if (!existing.PayloadHash.Equals(payloadHash))
        {
            return new WorkflowIdempotencyReservation(
                WorkflowIdempotencyResolution.Conflict,
                existing.RecordId,
                CanonicalResult: null);
        }

        if (existing.State == WorkflowIdempotencyState.Completed)
        {
            if (existing.CanonicalResult is null)
            {
                throw new InvalidOperationException(
                    "A completed idempotency record requires its canonical result.");
            }

            return new WorkflowIdempotencyReservation(
                WorkflowIdempotencyResolution.Replay,
                existing.RecordId,
                existing.CanonicalResult);
        }

        return new WorkflowIdempotencyReservation(
            WorkflowIdempotencyResolution.Proceed,
            existing.RecordId,
            CanonicalResult: null);
    }

    public async Task CompleteAsync(
        WorkflowIdempotencyReservation reservation,
        WorkflowPayloadHash payloadHash,
        long closedStateId,
        CompleteWorkflowTaskResult canonicalResult,
        WorkflowTransitionScope scope,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(reservation);
        ArgumentNullException.ThrowIfNull(payloadHash);
        ArgumentNullException.ThrowIfNull(canonicalResult);
        ArgumentNullException.ThrowIfNull(scope);

        if (reservation.Resolution != WorkflowIdempotencyResolution.Proceed
            || !reservation.RecordId.HasValue
            || closedStateId <= 0)
        {
            throw new InvalidOperationException(
                "Only a reserved idempotency record can be completed.");
        }

        var affectedRows = await _store.CompleteAsync(
                reservation.RecordId.Value,
                payloadHash,
                closedStateId,
                canonicalResult,
                scope,
                cancellationToken)
            .ConfigureAwait(false);

        if (affectedRows != 1)
        {
            throw new InvalidOperationException(
                "The idempotency completion must affect exactly one reserved record.");
        }
    }
}

/// <summary>
/// MySQL/Dapper persistence for D-05. Table and column names are a verified
/// server-side schema contract; values are always parameterized.
/// </summary>
public sealed class MySqlWorkflowIdempotencyStore : IWorkflowIdempotencyStore
{
    private const string ReservedState = "RESERVED";
    private const string CompletedState = "COMPLETED";
    private const string CompletedResultCode = "WORKFLOW_TERMINATION_COMPLETED";

    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        PropertyNameCaseInsensitive = true
    };

    public async Task<long?> TryReserveAsync(
        WorkflowIdempotencyKey key,
        WorkflowPayloadHash payloadHash,
        WorkflowTransitionScope scope,
        CancellationToken cancellationToken)
    {
        try
        {
            var affectedRows = await scope.Connection.ExecuteAsync(new CommandDefinition(
                """
                INSERT INTO workflow_terminaciones_idempotencia
                (
                    inicio_tareas_workflow_id_tarea,
                    id_usuario_workflow,
                    operacion,
                    client_request_id,
                    payload_hash,
                    estado,
                    fecha_creacion,
                    fecha_actualizacion,
                    fecha_expiracion
                )
                VALUES
                (
                    @TaskId,
                    @WorkflowUserId,
                    @Operation,
                    @ClientRequestId,
                    @PayloadHash,
                    @State,
                    @CreatedAt,
                    @CreatedAt,
                    @ExpiresAt
                );
                """,
                CreateReservationParameters(key, payloadHash),
                scope.Transaction,
                cancellationToken: cancellationToken)).ConfigureAwait(false);

            if (affectedRows != 1)
            {
                throw new InvalidOperationException(
                    "The idempotency reservation must affect exactly one record.");
            }

            return await scope.Connection.QuerySingleAsync<long>(new CommandDefinition(
                "SELECT LAST_INSERT_ID();",
                transaction: scope.Transaction,
                cancellationToken: cancellationToken)).ConfigureAwait(false);
        }
        catch (MySqlException exception) when (exception.Number == 1062)
        {
            return null;
        }
    }

    public async Task<WorkflowIdempotencyStoredRecord?> ReadForUpdateAsync(
        WorkflowIdempotencyKey key,
        WorkflowTransitionScope scope,
        CancellationToken cancellationToken)
    {
        var row = await scope.Connection.QuerySingleOrDefaultAsync<IdempotencyRow>(new CommandDefinition(
            """
            SELECT
                id_terminacion_idempotencia AS RecordId,
                payload_hash AS PayloadHash,
                estado AS State,
                resultado_canonico AS CanonicalResult
            FROM workflow_terminaciones_idempotencia
            WHERE inicio_tareas_workflow_id_tarea = @TaskId
              AND id_usuario_workflow = @WorkflowUserId
              AND operacion = @Operation
              AND client_request_id = @ClientRequestId
            FOR UPDATE;
            """,
            CreateKeyParameters(key),
            scope.Transaction,
            cancellationToken: cancellationToken)).ConfigureAwait(false);

        if (row is null)
        {
            return null;
        }

        var state = ParseState(row.State);
        var canonicalResult = state == WorkflowIdempotencyState.Completed
            ? DeserializeCanonicalResult(row.CanonicalResult)
            : null;

        return new WorkflowIdempotencyStoredRecord(
            row.RecordId,
            new WorkflowPayloadHash(row.PayloadHash),
            state,
            canonicalResult);
    }

    public Task<int> CompleteAsync(
        long recordId,
        WorkflowPayloadHash payloadHash,
        long closedStateId,
        CompleteWorkflowTaskResult canonicalResult,
        WorkflowTransitionScope scope,
        CancellationToken cancellationToken)
    {
        var updatedAt = DateTime.UtcNow;
        var parameters = new
        {
            RecordId = recordId,
            PayloadHash = payloadHash.Value,
            ClosedStateId = closedStateId,
            SuccessorTaskId = canonicalResult.SuccessorTaskId,
            AuditLogId = canonicalResult.AuditLogId,
            canonicalResult.RadicacionUpdated,
            State = CompletedState,
            ResultCode = CompletedResultCode,
            CanonicalResult = JsonSerializer.Serialize(canonicalResult, JsonOptions),
            UpdatedAt = updatedAt,
            ReservedState
        };

        return scope.Connection.ExecuteAsync(new CommandDefinition(
            """
            UPDATE workflow_terminaciones_idempotencia
            SET estado = @State,
                id_estado_cerrado = @ClosedStateId,
                id_tarea_sucesora = @SuccessorTaskId,
                id_log_workflow = @AuditLogId,
                radicacion_actualizada = @RadicacionUpdated,
                codigo_resultado = @ResultCode,
                resultado_canonico = @CanonicalResult,
                fecha_actualizacion = @UpdatedAt
            WHERE id_terminacion_idempotencia = @RecordId
              AND payload_hash = @PayloadHash
              AND estado = @ReservedState;
            """,
            parameters,
            scope.Transaction,
            cancellationToken: cancellationToken));
    }

    private static object CreateReservationParameters(
        WorkflowIdempotencyKey key,
        WorkflowPayloadHash payloadHash)
    {
        var createdAt = DateTime.UtcNow;
        return new
        {
            key.TaskId,
            key.WorkflowUserId,
            Operation = (int)key.Operation,
            key.ClientRequestId,
            PayloadHash = payloadHash.Value,
            State = ReservedState,
            CreatedAt = createdAt,
            ExpiresAt = createdAt.AddDays(1)
        };
    }

    private static object CreateKeyParameters(WorkflowIdempotencyKey key) => new
    {
        key.TaskId,
        key.WorkflowUserId,
        Operation = (int)key.Operation,
        key.ClientRequestId
    };

    private static WorkflowIdempotencyState ParseState(string state) =>
        state.ToUpperInvariant() switch
        {
            ReservedState => WorkflowIdempotencyState.Reserved,
            CompletedState => WorkflowIdempotencyState.Completed,
            _ => throw new InvalidOperationException("The idempotency state is outside the D-05 contract.")
        };

    private static CompleteWorkflowTaskResult DeserializeCanonicalResult(string? canonicalResult)
    {
        if (string.IsNullOrWhiteSpace(canonicalResult))
        {
            throw new InvalidOperationException(
                "A completed idempotency record requires its canonical result.");
        }

        return JsonSerializer.Deserialize<CompleteWorkflowTaskResult>(canonicalResult, JsonOptions)
            ?? throw new InvalidOperationException(
                "The persisted canonical idempotency result is invalid.");
    }

    private sealed class IdempotencyRow
    {
        public long RecordId { get; init; }
        public string PayloadHash { get; init; } = string.Empty;
        public string State { get; init; } = string.Empty;
        public string? CanonicalResult { get; init; }
    }
}
