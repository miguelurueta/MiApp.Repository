using MiApp.Models.Models.Workflow.Terminar;
using MiApp.Repository.DataAccess;
using System.Text.Json;

namespace MiApp.Repository.Repositorio.Workflow.Terminar;

public sealed class DapperCrudWorkflowSuccessorTaskStore(
    IDapperCrudTransactionalEngine crud,
    IWorkflowDatabaseDialect dialect) : IWorkflowSuccessorTaskStore
{
    public async Task<long> InsertStartAsync(TrustedWorkflowSuccessorInstruction instruction, WorkflowTransitionScope scope, CancellationToken cancellationToken)
    {
        var options = InsertOptions(dialect.WorkflowCrudTable("inicio_tareas_workflow"), "id_Tarea", new Dictionary<string, object>
        {
            ["Rutas_Workflow_id_Ruta"] = instruction.RouteId,
            ["Fecha_Ini_Workflow"] = DateTime.UtcNow,
            ["Flag_sistema"] = 1,
            ["id_dat_ext"] = instruction.DataExtensionId
        });
        var result = await crud.InsertLongBeginTransV2Async(options, scope.Connection, scope.Transaction, cancellationToken).ConfigureAwait(false);
        if (!result.Success || result.TotalRecords != 1 || result.Data.SingleOrDefault() <= 0)
            throw new InvalidOperationException("The workflow successor start must create exactly one persistent row.");
        return result.Data.Single();
    }

    public async Task<int> InsertActiveStateAsync(long successorTaskId, TrustedWorkflowSuccessorInstruction instruction, WorkflowTransitionScope scope, CancellationToken cancellationToken)
    {
        var result = await crud.InsertExactBeginTransV2Async(InsertOptions(
            dialect.WorkflowCrudTable("estados_tarea_workflow"), string.Empty,
            new Dictionary<string, object>
            {
                ["Inicio_Tareas_Workflow_Rutas_Workflow_id_Ruta"] = instruction.RouteId,
                ["Inicio_Tareas_Workflow_id_Tarea"] = successorTaskId,
                ["Id_Actividad"] = instruction.ActivityId,
                ["FECHA_INICIO"] = DateTime.UtcNow,
                ["ESTADO_PRIORIDAD"] = 0,
                ["ESTADO_TAREA"] = 0,
                ["Id_Usuario"] = instruction.WorkflowUserId.HasValue ? instruction.WorkflowUserId.Value : DBNull.Value,
                ["ID_FLUJO_TRABAJO"] = instruction.FlowId,
                ["ID_ACTIVIDAD_FLUJO_TRABAJO"] = instruction.FlowActivityId,
                ["ID_USUARIO_WORKFLOW_FLUJO_TRABAJO"] = instruction.FlowWorkflowUserId,
                ["ESTADO_RECUPERACION_FLUJO_TRABAJO"] = instruction.RecoveryState,
                ["ESTADO_ACTIVIDA_MODULO_RAD"] = instruction.RadicacionActivityState
            }), scope.Connection, scope.Transaction, cancellationToken).ConfigureAwait(false);
        if (!result.Success) throw new InvalidOperationException("The workflow successor state insert failed.");
        return result.TotalRecords ?? 0;
    }

    internal static QueryOptions InsertOptions(string table, string identity, Dictionary<string, object> values) => new()
    {
        TableName = table,
        IdentityColumn = identity,
        ReglasValidacionCampo = values,
        CampoParameterRegla = values.Keys.Select(Field).ToList()
    };

    private static CampoParameterRegla Field(string name) => new()
    {
        Nombre = name,
        CampoTipo = new CampoTipo { Tipo = "object", EsUnico = false }
    };
}

public sealed class DapperCrudWorkflowRadicacionTransitionStore(
    IDapperCrudTransactionalEngine crud,
    IWorkflowDatabaseDialect dialect) : IWorkflowRadicacionTransitionStore
{
    public async Task<int> UpdateAsync(WorkflowAtomicTopology topology, TrustedRadicacionStateTransition transition, WorkflowTransitionScope scope, CancellationToken cancellationToken)
    {
        var schema = topology.RadicacionSchema ?? throw new InvalidOperationException("Trusted DA schema required.");
        var result = await crud.UpdateExactBeginTransV2Async(new QueryOptions
        {
            TableName = dialect.RadicacionCrudTable(schema, "ra_rad_estados_modulo_radicacion"),
            UpdateValues = new() { ["estado"] = transition.TargetState },
            Filters = new()
            {
                ["id_estado_radicado"] = transition.RadicacionStateId,
                ["id_tarea_workflow"] = transition.WorkflowTaskId,
                ["estado"] = transition.ExpectedState
            }
        }, scope.Connection, scope.Transaction, cancellationToken).ConfigureAwait(false);
        if (!result.Success) throw new InvalidOperationException("The DA conditional update failed.");
        return result.TotalRecords ?? 0;
    }
}

public sealed class DapperCrudWorkflowTerminationAuditStore(
    IDapperCrudTransactionalEngine crud,
    IWorkflowDatabaseDialect dialect) : IWorkflowTerminationAuditStore
{
    public async Task<long> InsertAsync(TrustedWorkflowTerminationAudit audit, WorkflowTransitionScope scope, CancellationToken cancellationToken)
    {
        var details = $"terminacion=normal;estado_cerrado={audit.ClosedStateId};tarea_sucesora={audit.SuccessorTaskId};radicacion_actualizada={(audit.RadicacionUpdated ? 1 : 0)}";
        var result = await crud.InsertLongBeginTransV2Async(
            DapperCrudWorkflowSuccessorTaskStore.InsertOptions(dialect.WorkflowCrudTable("wf_log_workflow"), "id_log_workflow", new Dictionary<string, object>
            {
                ["usuario_workflow_idU_suario"] = audit.WorkflowUserId,
                ["fecha_hora"] = DateTime.UtcNow,
                ["operacion"] = "Termina",
                ["ID_TAREA_WORKFLOW"] = audit.WorkflowTaskId,
                ["datos_operacion"] = details,
                ["opcion"] = 4,
                ["descripcion_opcion"] = "TERMINACION NORMAL",
                ["ip_transacion"] = string.Empty,
                ["id_operacion"] = audit.ClosedStateId
            }), scope.Connection, scope.Transaction, cancellationToken).ConfigureAwait(false);
        if (!result.Success || result.TotalRecords != 1 || result.Data.SingleOrDefault() <= 0)
            throw new InvalidOperationException("The workflow audit insert must affect exactly one record.");
        return result.Data.Single();
    }
}

/// <summary>
/// Keeps the provider-specific locking read in the selected store, while the
/// ordinary conditional update is executed by the shared CRUD component.
/// </summary>
public sealed class DapperCrudWorkflowTaskTransitionStore(
    IDapperCrudTransactionalEngine crud,
    IWorkflowDatabaseDialect dialect,
    IWorkflowTaskLockReader lockReader) : IWorkflowTaskTransitionStore
{
    private const int ActiveTaskState = 0;

    public Task<IReadOnlyList<WorkflowLockedActiveTask>> LockActiveAsync(
        long taskId,
        WorkflowTransitionScope scope,
        CancellationToken cancellationToken) =>
        lockReader.LockActiveAsync(taskId, scope, cancellationToken);

    public async Task<int> CloseAsync(
        WorkflowLockedActiveTask task,
        WorkflowTransitionScope scope,
        CancellationToken cancellationToken)
    {
        var result = await crud.UpdateExactBeginTransV2Async(new QueryOptions
        {
            TableName = dialect.WorkflowCrudTable("estados_tarea_workflow"),
            UpdateValues = new() { ["FECHA_FIN"] = DateTime.UtcNow },
            Filters = new()
            {
                ["id_Estado"] = task.StateId,
                ["Inicio_Tareas_Workflow_id_Tarea"] = task.TaskId,
                ["ESTADO_TAREA"] = ActiveTaskState
            },
            NullFilters = ["FECHA_FIN"]
        }, scope.Connection, scope.Transaction, cancellationToken).ConfigureAwait(false);

        if (!result.Success)
            throw new InvalidOperationException("The workflow task conditional close failed.");
        return result.TotalRecords ?? 0;
    }
}

/// <summary>
/// Uses the common transactional CRUD contract for both idempotency writes.
/// The provider adapters remain responsible only for the row-locking read.
/// </summary>
public sealed class DapperCrudWorkflowIdempotencyStore(
    IDapperCrudTransactionalEngine crud,
    IWorkflowDatabaseDialect dialect,
    IWorkflowIdempotencyLockReader lockReader) : IWorkflowIdempotencyStore
{
    private const string ReservedState = "RESERVED";
    private const string CompletedState = "COMPLETED";
    private static readonly JsonSerializerOptions JsonOptions = new() { PropertyNameCaseInsensitive = true };

    public async Task<long?> TryReserveAsync(
        WorkflowIdempotencyKey key,
        WorkflowPayloadHash payloadHash,
        WorkflowTransitionScope scope,
        CancellationToken cancellationToken)
    {
        var now = DateTime.UtcNow;
        var result = await crud.InsertLongBeginTransV2Async(
            DapperCrudWorkflowSuccessorTaskStore.InsertOptions(
                dialect.WorkflowCrudTable("workflow_terminaciones_idempotencia"),
                "id_terminacion_idempotencia",
                new Dictionary<string, object>
                {
                    ["inicio_tareas_workflow_id_tarea"] = key.TaskId,
                    ["id_usuario_workflow"] = key.WorkflowUserId,
                    ["operacion"] = (int)key.Operation,
                    ["client_request_id"] = key.ClientRequestId,
                    ["payload_hash"] = payloadHash.Value,
                    ["estado"] = ReservedState,
                    ["fecha_creacion"] = now,
                    ["fecha_actualizacion"] = now,
                    ["fecha_expiracion"] = now.AddDays(1)
                }), scope.Connection, scope.Transaction, cancellationToken).ConfigureAwait(false);

        if (!result.Success && result.ErrorKind == DatabaseErrorKind.DuplicateKey)
            return null;
        if (!result.Success || result.TotalRecords != 1 || result.Data.SingleOrDefault() <= 0)
            throw new InvalidOperationException("The idempotency reservation must create exactly one record.");
        return result.Data.Single();
    }

    public Task<WorkflowIdempotencyStoredRecord?> ReadForUpdateAsync(
        WorkflowIdempotencyKey key,
        WorkflowTransitionScope scope,
        CancellationToken cancellationToken) =>
        lockReader.ReadForUpdateAsync(key, scope, cancellationToken);

    public async Task<int> CompleteAsync(
        long recordId,
        WorkflowPayloadHash payloadHash,
        long closedStateId,
        CompleteWorkflowTaskResult canonicalResult,
        WorkflowTransitionScope scope,
        CancellationToken cancellationToken)
    {
        var result = await crud.UpdateExactBeginTransV2Async(new QueryOptions
        {
            TableName = dialect.WorkflowCrudTable("workflow_terminaciones_idempotencia"),
            UpdateValues = new()
            {
                ["estado"] = CompletedState,
                ["id_estado_cerrado"] = closedStateId,
                ["id_tarea_sucesora"] = canonicalResult.SuccessorTaskId.HasValue ? canonicalResult.SuccessorTaskId.Value : DBNull.Value,
                ["id_log_workflow"] = canonicalResult.AuditLogId,
                ["radicacion_actualizada"] = canonicalResult.RadicacionUpdated,
                ["codigo_resultado"] = "WORKFLOW_TERMINATION_COMPLETED",
                ["resultado_canonico"] = JsonSerializer.Serialize(canonicalResult, JsonOptions),
                ["fecha_actualizacion"] = DateTime.UtcNow
            },
            Filters = new()
            {
                ["id_terminacion_idempotencia"] = recordId,
                ["payload_hash"] = payloadHash.Value,
                ["estado"] = ReservedState
            }
        }, scope.Connection, scope.Transaction, cancellationToken).ConfigureAwait(false);

        if (!result.Success)
            throw new InvalidOperationException("The idempotency completion update failed.");
        return result.TotalRecords ?? 0;
    }
}
