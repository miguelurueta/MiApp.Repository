using MiApp.Models.Models.Workflow.Terminar;
using MiApp.Repository.DataAccess;

namespace MiApp.Repository.Repositorio.Workflow.Terminar;

public sealed record WorkflowSuccessorGroupRow
{
    public WorkflowSuccessorGroupRow()
    {
    }

    public WorkflowSuccessorGroupRow(int groupId, int routeId, int activityId)
    {
        GroupId = groupId;
        RouteId = routeId;
        ActivityId = activityId;
    }

    public int GroupId { get; set; }
    public int RouteId { get; set; }
    public int ActivityId { get; set; }
}

public interface IWorkflowSuccessorDestinationRepository
{
    Task<IReadOnlyList<WorkflowSuccessorGroupRow>> FindActiveGroupsAsync(
        int routeId,
        int activityId,
        string workflowAlias,
        CancellationToken cancellationToken);

    Task<bool> IsActiveUserAsync(
        int workflowUserId,
        int routeId,
        string workflowAlias,
        CancellationToken cancellationToken);
}

public sealed class WorkflowSuccessorDestinationRepository(IDapperCrudEngine crud, IWorkflowDatabaseDialect dialect)
    : IWorkflowSuccessorDestinationRepository
{
    public async Task<IReadOnlyList<WorkflowSuccessorGroupRow>> FindActiveGroupsAsync(
        int routeId, int activityId, string workflowAlias, CancellationToken cancellationToken)
    {
        if (routeId <= 0 || activityId <= 0 || string.IsNullOrWhiteSpace(workflowAlias)) return [];
        cancellationToken.ThrowIfCancellationRequested();
        var result = await crud.GetAllAsync<WorkflowSuccessorGroupRow>(new QueryOptions
        {
            DefaultAlias = workflowAlias,
            TableName = dialect.WorkflowCrudTable("grupos_workflow"),
            RawSelect = "Id_Grupo AS GroupId, Rutas_Workflow_id_Ruta AS RouteId, id_Actividad AS ActivityId",
            Filters = new() { ["Rutas_Workflow_id_Ruta"] = routeId, ["id_Actividad"] = activityId, ["Estado_Grupo"] = 1 },
            Limit = 2
        }).ConfigureAwait(false);
        cancellationToken.ThrowIfCancellationRequested();
        if (!result.Success) throw WorkflowPersistenceFailure.From(result, WorkflowFailureOperation.ReadDestination);
        return result.Data.ToArray();
    }

    public async Task<bool> IsActiveUserAsync(
        int workflowUserId, int routeId, string workflowAlias, CancellationToken cancellationToken)
    {
        if (workflowUserId <= 0 || routeId <= 0 || string.IsNullOrWhiteSpace(workflowAlias)) return false;
        cancellationToken.ThrowIfCancellationRequested();
        var result = await crud.GetAllAsync<ActiveWorkflowUserRow>(new QueryOptions
        {
            DefaultAlias = workflowAlias,
            TableName = dialect.WorkflowCrudTable("usuario_workflow"),
            RawSelect = "idU_suario AS WorkflowUserId",
            Filters = new() { ["idU_suario"] = workflowUserId, ["Grupos_Workflow_Rutas_Workflow_id_Ruta"] = routeId, ["ESTADO_USUARIO"] = 1 },
            Limit = 2
        }).ConfigureAwait(false);
        cancellationToken.ThrowIfCancellationRequested();
        if (!result.Success) throw WorkflowPersistenceFailure.From(result, WorkflowFailureOperation.ReadDestination);
        return result.TotalRecords == 1;
    }

    private sealed class ActiveWorkflowUserRow
    {
        public int WorkflowUserId { get; set; }
    }
}
