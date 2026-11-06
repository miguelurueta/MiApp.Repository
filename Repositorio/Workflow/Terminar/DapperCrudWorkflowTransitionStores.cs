using Dapper;
using MiApp.Models.Models.Workflow.Terminar;
using MiApp.Repository.DataAccess;
using System.Text.Json;

namespace MiApp.Repository.Repositorio.Workflow.Terminar;

public sealed class DapperCrudWorkflowSuccessorTaskStore(
    IDapperCrudTransactionalEngine crud,
    IWorkflowDatabaseDialect dialect) : IWorkflowSuccessorTaskStore
{
    public Task<long> InsertActiveStateAsync(
        long workflowTaskId,
        TrustedWorkflowSuccessorInstruction instruction,
        WorkflowTransitionScope scope,
        CancellationToken cancellationToken) =>
        InsertActiveStateAsync(workflowTaskId, instruction.ToStateInstruction(), scope, cancellationToken);

    public async Task<long> InsertActiveStateAsync(
        long workflowTaskId,
        TrustedWorkflowStateInstruction instruction,
        WorkflowTransitionScope scope,
        CancellationToken cancellationToken)
    {
        var result = await crud.InsertLongBeginTransV2Async(InsertOptions(
            dialect.WorkflowCrudTable("estados_tarea_workflow"), "id_Estado",
            new Dictionary<string, object>
            {
                ["Inicio_Tareas_Workflow_Rutas_Workflow_id_Ruta"] = instruction.RouteId,
                ["Inicio_Tareas_Workflow_id_Tarea"] = workflowTaskId,
                ["Id_Actividad"] = instruction.ActivityId,
                ["FECHA_INICIO"] = DateTime.Now,
                ["ESTADO_PRIORIDAD"] = instruction.StatePriority,
                ["ESTADO_TAREA"] = 0,
                ["Id_Usuario"] = instruction.WorkflowUserId.HasValue ? instruction.WorkflowUserId.Value : null!,
                ["ID_FLUJO_TRABAJO"] = instruction.FlowId,
                ["ID_ACTIVIDAD_FLUJO_TRABAJO"] = instruction.FlowActivityId,
                ["ID_USUARIO_WORKFLOW_FLUJO_TRABAJO"] = instruction.FlowWorkflowUserId,
                ["ESTADO_RECUPERACION_FLUJO_TRABAJO"] = instruction.RecoveryState,
                ["ESTADO_ACTIVIDA_MODULO_RAD"] = instruction.RadicacionActivityState
            }), scope.Connection, scope.Transaction, cancellationToken).ConfigureAwait(false);
        if (!result.Success || result.TotalRecords != 1 || result.Data.SingleOrDefault() <= 0)
            throw WorkflowPersistenceFailure.From(result, WorkflowFailureOperation.CreateState);
        return result.Data.Single();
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

/// <summary>Actualiza DA en la transacción Workflow y revalida el contexto inicial manual cuando el plan lo exige.</summary>
/// <param name="crud">CRUD transaccional que informa la cantidad exacta de filas afectadas.</param>
/// <param name="dialect">Calificación de tablas por proveedor.</param>
/// <param name="radicacionManualContextRepository">Revalidación de contexto manual, registrada obligatoriamente en producción.</param>
public sealed class DapperCrudWorkflowRadicacionTransitionStore(
    IDapperCrudTransactionalEngine crud,
    IWorkflowDatabaseDialect dialect,
    IWorkflowRadicacionManualContextRepository? radicacionManualContextRepository = null) : IWorkflowRadicacionTransitionStore
{
    /// <summary>Revalida el envío manual y aplica el cambio DA condicionado; conserva el enlace gestionado existente.</summary>
    /// <param name="topology">Topología confiable que califica el esquema DA de la sesión.</param>
    /// <param name="transition">Estado esperado/destino y contexto interno preparado por el servidor.</param>
    /// <param name="scope">Conexión y transacción únicas del motor Workflow.</param>
    /// <param name="cancellationToken">Cancelación de revalidación y escritura.</param>
    /// <returns>Cantidad real de filas DA actualizadas; el repositorio superior exige exactamente una.</returns>
    public async Task<int> UpdateAsync(WorkflowAtomicTopology topology, TrustedRadicacionStateTransition transition, WorkflowTransitionScope scope, CancellationToken cancellationToken)
    {
        var schema = topology.RadicacionSchema ?? throw new InvalidOperationException("Trusted DA schema required.");
        if (transition.ContextoInicialManual is not null)
        {
            if (radicacionManualContextRepository is null)
                throw new WorkflowPersistenceFailureException(WorkflowFailureOperation.UpdateRadicacion,
                    failureCause: WorkflowFailureCause.RadicacionConfigurationInvalid);
            await radicacionManualContextRepository.RevalidarContextoInicialAsync(
                topology, transition.ContextoInicialManual, scope, cancellationToken).ConfigureAwait(false);
        }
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
        if (!result.Success) throw WorkflowPersistenceFailure.From(result, WorkflowFailureOperation.UpdateRadicacion);

        if (transition.BindLegacyResponse)
        {
            if (transition.ResponseId <= 0 || transition.WorkflowRouteId <= 0)
                throw new InvalidOperationException("Trusted legacy response binding is incomplete.");

            int responseAffected;
            try
            {
                responseAffected = await scope.Connection.ExecuteAsync(new CommandDefinition(
                $"""
                UPDATE {dialect.RadicacionCrudTable(schema, "ra_respuesta_radicado")}
                SET ID_RUTA_WF = @WorkflowRouteId,
                    ID_TAREA_WF = @WorkflowTaskId
                WHERE ID_RESPUESTA_RADICADO = @ResponseId
                  AND (ID_RUTA_WF IS NULL OR ID_RUTA_WF = 0 OR ID_RUTA_WF = @WorkflowRouteId)
                  AND (ID_TAREA_WF IS NULL OR ID_TAREA_WF = 0 OR ID_TAREA_WF = @WorkflowTaskId);
                """,
                new
                {
                    transition.WorkflowRouteId,
                    transition.WorkflowTaskId,
                    transition.ResponseId
                },
                scope.Transaction,
                cancellationToken: cancellationToken)).ConfigureAwait(false);
            }
            catch (OperationCanceledException) { throw; }
            catch (Exception exception)
            { throw new WorkflowPersistenceFailureException(WorkflowFailureOperation.BindResponse, exception); }
            if (responseAffected != 1)
                throw new WorkflowPersistenceFailureException(WorkflowFailureOperation.BindResponse, failureCause: WorkflowFailureCause.PersistenceContract);
        }

        return result.TotalRecords ?? 0;
    }
}

public sealed class DapperCrudWorkflowTerminationAuditStore(
    IDapperCrudTransactionalEngine crud,
    IWorkflowDatabaseDialect dialect) : IWorkflowTerminationAuditStore
{
    public async Task<long> InsertAsync(TrustedWorkflowTerminationAudit audit, WorkflowTransitionScope scope, CancellationToken cancellationToken)
    {
        var operation = audit.Operation == WorkflowTransitionOperation.Final ? "final" : "normal";
        var source = audit.Source == WorkflowTerminationSource.ManagedDestination
            ? "managed_destination"
            : "manual_connector";
        var connector = audit.ConnectorId?.ToString(System.Globalization.CultureInfo.InvariantCulture) ?? "null";
        var details = $"terminacion={operation};origen={source};conector={connector};estado_cerrado={audit.ClosedStateId};estado_creado={audit.EffectiveCreatedStateId};radicacion_actualizada={(audit.RadicacionUpdated ? 1 : 0)}";
        var result = await crud.InsertLongBeginTransV2Async(
            DapperCrudWorkflowSuccessorTaskStore.InsertOptions(dialect.WorkflowCrudTable("wf_log_workflow"), "id_log_workflow", new Dictionary<string, object>
            {
                ["usuario_workflow_idU_suario"] = audit.WorkflowUserId,
                ["fecha_hora"] = DateTime.Now,
                ["operacion"] = "Termina",
                ["ID_TAREA_WORKFLOW"] = audit.WorkflowTaskId,
                ["datos_operacion"] = details,
                ["opcion"] = 4,
                ["descripcion_opcion"] = audit.Source == WorkflowTerminationSource.ManagedDestination
                    ? "TERMINACION DESTINO GESTIONADO"
                    : audit.Operation == WorkflowTransitionOperation.Final
                    ? "TERMINACION FINAL"
                    : "TERMINACION NORMAL",
                ["ip_transacion"] = string.Empty,
                ["id_operacion"] = audit.ClosedStateId
            }), scope.Connection, scope.Transaction, cancellationToken).ConfigureAwait(false);
        if (!result.Success || result.TotalRecords != 1 || result.Data.SingleOrDefault() <= 0)
            throw WorkflowPersistenceFailure.From(result, WorkflowFailureOperation.WriteAudit);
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
        var closedAt = DateTime.Now;
        var selectedAt = task.SelectedAt ?? task.StartedAt;
        var selectionDurationMinutes = MinutesBetween(selectedAt, closedAt);
        var totalDurationMinutes = MinutesBetween(task.StartedAt, closedAt);
        var updateValues = new Dictionary<string, object>
        {
            ["FECHA_FIN"] = closedAt,
            ["Duracion_Seleccion_Fin"] = selectionDurationMinutes,
            ["TOTAL_DURACION_ACTIVIDAD"] = totalDurationMinutes,
            ["ESTADO_ACTIVIDA_MODULO_RAD"] = 0
        };
        if (!task.SelectedAt.HasValue)
        {
            updateValues["FECHA_SELECCION"] = selectedAt;
            updateValues["Duracion_Inicio_Seleccion"] = 0;
        }
        var result = await crud.UpdateExactBeginTransV2Async(new QueryOptions
        {
            TableName = dialect.WorkflowCrudTable("estados_tarea_workflow"),
            UpdateValues = updateValues,
            Filters = new()
            {
                ["id_Estado"] = task.StateId,
                ["Inicio_Tareas_Workflow_id_Tarea"] = task.TaskId,
                ["ESTADO_TAREA"] = ActiveTaskState
            },
            NullFilters = ["FECHA_FIN"]
        }, scope.Connection, scope.Transaction, cancellationToken).ConfigureAwait(false);

        if (!result.Success)
            throw WorkflowPersistenceFailure.From(result, WorkflowFailureOperation.CloseSource);
        return result.TotalRecords ?? 0;
    }

    private static long MinutesBetween(DateTime from, DateTime to) =>
        Convert.ToInt64(Math.Abs((to - from).TotalMinutes));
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
        var now = DateTime.Now;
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
            throw WorkflowPersistenceFailure.From(result, WorkflowFailureOperation.ReserveIdempotency);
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
                // Historical physical name retained for compatibility. It stores
                // the identifier of the state created by the transition.
                ["id_tarea_sucesora"] = canonicalResult.CreatedStateId.HasValue ? canonicalResult.CreatedStateId.Value : DBNull.Value,
                ["id_log_workflow"] = canonicalResult.AuditLogId,
                ["radicacion_actualizada"] = canonicalResult.RadicacionUpdated,
                ["codigo_resultado"] = "WORKFLOW_TERMINATION_COMPLETED",
                ["resultado_canonico"] = JsonSerializer.Serialize(canonicalResult, JsonOptions),
                ["fecha_actualizacion"] = DateTime.Now
            },
            Filters = new()
            {
                ["id_terminacion_idempotencia"] = recordId,
                ["payload_hash"] = payloadHash.Value,
                ["estado"] = ReservedState
            }
        }, scope.Connection, scope.Transaction, cancellationToken).ConfigureAwait(false);

        if (!result.Success)
            throw WorkflowPersistenceFailure.From(result, WorkflowFailureOperation.CompleteIdempotency);
        return result.TotalRecords ?? 0;
    }
}
