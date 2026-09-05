using System.Text.Json;
using Dapper;
using MiApp.Models.Models.Workflow.Terminar;

namespace MiApp.Repository.Repositorio.Workflow.Terminar;

public sealed class SqlServerWorkflowIdempotencyLockReader : IWorkflowIdempotencyLockReader
{
    private static readonly JsonSerializerOptions JsonOptions = new() { PropertyNameCaseInsensitive = true };

    public async Task<WorkflowIdempotencyStoredRecord?> ReadForUpdateAsync(WorkflowIdempotencyKey key, WorkflowTransitionScope scope, CancellationToken cancellationToken)
    {
        var row = await scope.Connection.QuerySingleOrDefaultAsync<Row>(new CommandDefinition("""
            SELECT id_terminacion_idempotencia RecordId,payload_hash PayloadHash,estado State,resultado_canonico CanonicalResult
            FROM [wf].[workflow_terminaciones_idempotencia] WITH (UPDLOCK,HOLDLOCK,ROWLOCK)
            WHERE inicio_tareas_workflow_id_tarea=@TaskId AND id_usuario_workflow=@WorkflowUserId AND operacion=@Operation AND client_request_id=@ClientRequestId;
            """, new { key.TaskId, key.WorkflowUserId, Operation = (int)key.Operation, key.ClientRequestId }, scope.Transaction, cancellationToken: cancellationToken));
        if (row is null) return null;
        var state = string.Equals(row.State, "COMPLETED", StringComparison.OrdinalIgnoreCase) ? WorkflowIdempotencyState.Completed : WorkflowIdempotencyState.Reserved;
        return new WorkflowIdempotencyStoredRecord(row.RecordId, new WorkflowPayloadHash(row.PayloadHash), state, state == WorkflowIdempotencyState.Completed ? JsonSerializer.Deserialize<CompleteWorkflowTaskResult>(row.CanonicalResult!, JsonOptions) : null);
    }

    private sealed record Row(long RecordId, string PayloadHash, string State, string? CanonicalResult);
}
