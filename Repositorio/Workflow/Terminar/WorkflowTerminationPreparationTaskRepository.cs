using MiApp.Models.Models.Workflow.Terminar;
using MiApp.Repository.DataAccess;

namespace MiApp.Repository.Repositorio.Workflow.Terminar;

public sealed record WorkflowTerminationPreparationTask
{
    public WorkflowTerminationPreparationTask()
    {
    }

    public WorkflowTerminationPreparationTask(
        long stateId,
        long taskId,
        int routeId,
        int activityId,
        int? workflowUserId,
        int flowId,
        int flowActivityId,
        int flowWorkflowUserId,
        int recoveryState,
        int radicacionActivityState,
        int statePriority,
        int dataExtensionId)
    {
        StateId = stateId;
        TaskId = taskId;
        RouteId = routeId;
        ActivityId = activityId;
        WorkflowUserId = workflowUserId;
        FlowId = flowId;
        FlowActivityId = flowActivityId;
        FlowWorkflowUserId = flowWorkflowUserId;
        RecoveryState = recoveryState;
        RadicacionActivityState = radicacionActivityState;
        StatePriority = statePriority;
        DataExtensionId = dataExtensionId;
    }

    public long StateId { get; set; }
    public long TaskId { get; set; }
    public int RouteId { get; set; }
    public string? RouteName { get; set; }
    public int ActivityId { get; set; }
    public int? WorkflowUserId { get; set; }
    public int FlowId { get; set; }
    public int FlowActivityId { get; set; }
    public int FlowWorkflowUserId { get; set; }
    public int RecoveryState { get; set; }
    public int RadicacionActivityState { get; set; }
    public int StatePriority { get; set; }
    public int DataExtensionId { get; set; }
}

public interface IWorkflowTerminationPreparationTaskRepository
{
    Task<IReadOnlyList<WorkflowTerminationPreparationTask>> FindSelectedActiveAsync(
        long taskId,
        string workflowAlias,
        CancellationToken cancellationToken);

    Task<IReadOnlyList<WorkflowTerminationPreparationTask>> FindActiveAsync(
        long taskId,
        string workflowAlias,
        CancellationToken cancellationToken);
}

public sealed class WorkflowTerminationPreparationTaskRepository(
    IDapperCrudEngine crud,
    IWorkflowDatabaseDialect dialect)
    : IWorkflowTerminationPreparationTaskRepository
{
    public async Task<IReadOnlyList<WorkflowTerminationPreparationTask>> FindSelectedActiveAsync(
        long taskId, string workflowAlias, CancellationToken cancellationToken)
        => await WorkflowPreviewQuery.ReadAsync<WorkflowTerminationPreparationTask>(crud,
            WorkflowSelectedTaskQuery.Create(taskId, workflowAlias, dialect), cancellationToken)
            .ConfigureAwait(false);

    public async Task<IReadOnlyList<WorkflowTerminationPreparationTask>> FindActiveAsync(
        long taskId, string workflowAlias, CancellationToken cancellationToken)
        => await FindActiveCoreAsync(taskId, workflowAlias, requireSelection: false, cancellationToken)
            .ConfigureAwait(false);

    private async Task<IReadOnlyList<WorkflowTerminationPreparationTask>> FindActiveCoreAsync(
        long taskId, string workflowAlias, bool requireSelection, CancellationToken cancellationToken)
    {
        if (taskId <= 0) throw new ArgumentOutOfRangeException(nameof(taskId));
        if (string.IsNullOrWhiteSpace(workflowAlias))
            throw new ArgumentException("A trusted Workflow alias is required.", nameof(workflowAlias));

        cancellationToken.ThrowIfCancellationRequested();
        var result = await crud.GetAllAsync<WorkflowTerminationPreparationTask>(new QueryOptions
        {
            DefaultAlias = workflowAlias,
            TableName = $"{dialect.WorkflowCrudTable("estados_tarea_workflow")} etw",
            RawSelect = "etw.id_Estado AS StateId, etw.Inicio_Tareas_Workflow_id_Tarea AS TaskId, etw.Inicio_Tareas_Workflow_Rutas_Workflow_id_Ruta AS RouteId, etw.Id_Actividad AS ActivityId, etw.Id_Usuario AS WorkflowUserId, etw.ID_FLUJO_TRABAJO AS FlowId, etw.ID_ACTIVIDAD_FLUJO_TRABAJO AS FlowActivityId, etw.ID_USUARIO_WORKFLOW_FLUJO_TRABAJO AS FlowWorkflowUserId, etw.ESTADO_RECUPERACION_FLUJO_TRABAJO AS RecoveryState, etw.ESTADO_ACTIVIDA_MODULO_RAD AS RadicacionActivityState, etw.ESTADO_PRIORIDAD AS StatePriority, itw.id_dat_ext AS DataExtensionId",
            Joins =
            [
                $"INNER JOIN {dialect.WorkflowCrudTable("inicio_tareas_workflow")} itw ON itw.id_Tarea = etw.Inicio_Tareas_Workflow_id_Tarea AND itw.Rutas_Workflow_id_Ruta = etw.Inicio_Tareas_Workflow_Rutas_Workflow_id_Ruta"
            ],
            Filters = new()
            {
                ["Inicio_Tareas_Workflow_id_Tarea"] = taskId,
                ["ESTADO_TAREA"] = 0
            },
            AdvancedFilters = requireSelection
                ?
                [
                    new AdvancedFilterCondition { Column = "FECHA_SELECCION", Operators = "IS NOT NULL", Value = 0 },
                    new AdvancedFilterCondition { Column = "FECHA_FIN", Operators = "IS NULL", Value = 0 }
                ]
                :
                [
                    new AdvancedFilterCondition { Column = "FECHA_FIN", Operators = "IS NULL", Value = 0 }
                ],
            OrderByFields = [new OrderByField { Column = "id_Estado", Direction = "DESC" }],
            Limit = 2
        }).ConfigureAwait(false);
        cancellationToken.ThrowIfCancellationRequested();
        if (!result.Success)
            throw WorkflowPersistenceFailure.From(result, WorkflowFailureOperation.ReadTask);
        return result.Data.ToArray();
    }
}
