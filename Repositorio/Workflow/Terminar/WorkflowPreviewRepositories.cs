using System.Text.RegularExpressions;
using MiApp.Models.Models.Workflow.Terminar;
using MiApp.Repository.DataAccess;

namespace MiApp.Repository.Repositorio.Workflow.Terminar;

public interface IWorkflowPreviewIdentityRepository
{
    Task<IReadOnlyList<WorkflowPreviewIdentityRow>> FindByManagementUserAsync(
        int managementUserId,
        string workflowAlias,
        CancellationToken cancellationToken);
}

public interface IWorkflowTaskPreviewRepository
{
    Task<IReadOnlyList<WorkflowFlowActivityRow>> FindFlowActivityAsync(
        int flowActivityId, string workflowAlias, CancellationToken cancellationToken);
    Task<IReadOnlyList<WorkflowPreviewTaskRow>> FindSelectedActiveAsync(
        long taskId,
        string workflowAlias,
        CancellationToken cancellationToken);

    Task<IReadOnlyList<WorkflowPreviewTaskRow>> FindActiveAsync(
        long taskId,
        string workflowAlias,
        CancellationToken cancellationToken);

    Task<IReadOnlyList<WorkflowPreviewSourceRow>> ResolveConnectorSourceAsync(
        long taskId,
        string routeName,
        string workflowAlias,
        CancellationToken cancellationToken);
}

public interface IWorkflowConnectorPreviewRepository
{
    Task<IReadOnlyList<WorkflowPreviewRouteConnectorRow>> FindRouteAsync(
        int routeId,
        int sourceActivityId,
        int workflowGroupId,
        string workflowAlias,
        CancellationToken cancellationToken);

    Task<IReadOnlyList<WorkflowPreviewFlowConnectorRow>> FindFlowAsync(
        int workflowId,
        int sourceFlowActivityId,
        int workflowUserId,
        string workflowAlias,
        CancellationToken cancellationToken);
}

public sealed class WorkflowPreviewIdentityRepository(
    IDapperCrudEngine crud,
    IWorkflowDatabaseDialect dialect) : IWorkflowPreviewIdentityRepository
{
    public Task<IReadOnlyList<WorkflowPreviewIdentityRow>> FindByManagementUserAsync(
        int managementUserId,
        string workflowAlias,
        CancellationToken cancellationToken)
    {
        if (managementUserId <= 0) throw new ArgumentOutOfRangeException(nameof(managementUserId));
        ArgumentException.ThrowIfNullOrWhiteSpace(workflowAlias);

        return WorkflowPreviewQuery.ReadAsync<WorkflowPreviewIdentityRow>(crud, new QueryOptions
        {
            DefaultAlias = workflowAlias,
            TableName = dialect.WorkflowCrudTable("usuario_workflow"),
            RawSelect = "idU_suario AS WorkflowUserId, Grupos_Workflow_Id_Grupo AS WorkflowGroupId, Grupos_Workflow_Rutas_Workflow_id_Ruta AS WorkflowRouteId",
            Filters = new() { ["Relacion_Gestion"] = managementUserId },
            Limit = 2
        }, cancellationToken);
    }
}

public sealed partial class WorkflowTaskPreviewRepository(
    IDapperCrudEngine crud,
    IWorkflowDatabaseDialect dialect) : IWorkflowTaskPreviewRepository
{
    public Task<IReadOnlyList<WorkflowFlowActivityRow>> FindFlowActivityAsync(
        int flowActivityId, string workflowAlias, CancellationToken cancellationToken)
    {
        if (flowActivityId <= 0) throw new ArgumentOutOfRangeException(nameof(flowActivityId));
        ArgumentException.ThrowIfNullOrWhiteSpace(workflowAlias);
        return WorkflowPreviewQuery.ReadAsync<WorkflowFlowActivityRow>(crud, new QueryOptions
        {
            DefaultAlias = workflowAlias,
            TableName = dialect.WorkflowCrudTable("wf_registro_actividaes_flujos_trabajo"),
            RawSelect = "ID_REGISTRO_ACTIVIDAD_FLUJO_TRABAJO AS FlowActivityId, wf_flujos_trabajo_ID_WF_FLUJOS_TRABAJO AS FlowId, listado_actividades_workflow_Id_Actividad AS ActivityId",
            Filters = new() { ["ID_REGISTRO_ACTIVIDAD_FLUJO_TRABAJO"] = flowActivityId },
            Limit = 2
        }, cancellationToken);
    }
    [GeneratedRegex("^[A-Za-z_][A-Za-z0-9_]*$", RegexOptions.CultureInvariant)]
    private static partial Regex SafeIdentifier();

    public Task<IReadOnlyList<WorkflowPreviewTaskRow>> FindSelectedActiveAsync(
        long taskId,
        string workflowAlias,
        CancellationToken cancellationToken)
    {
        if (taskId <= 0) throw new ArgumentOutOfRangeException(nameof(taskId));
        ArgumentException.ThrowIfNullOrWhiteSpace(workflowAlias);

        return WorkflowPreviewQuery.ReadAsync<WorkflowPreviewTaskRow>(crud,
            WorkflowSelectedTaskQuery.Create(taskId, workflowAlias, dialect), cancellationToken);
    }

    public Task<IReadOnlyList<WorkflowPreviewTaskRow>> FindActiveAsync(
        long taskId,
        string workflowAlias,
        CancellationToken cancellationToken)
    {
        if (taskId <= 0) throw new ArgumentOutOfRangeException(nameof(taskId));
        ArgumentException.ThrowIfNullOrWhiteSpace(workflowAlias);
        return FindActiveCoreAsync(taskId, workflowAlias, requireSelection: false, cancellationToken);
    }

    private Task<IReadOnlyList<WorkflowPreviewTaskRow>> FindActiveCoreAsync(
        long taskId,
        string workflowAlias,
        bool requireSelection,
        CancellationToken cancellationToken)
    {
        var conditions = new List<string>
        {
            "AND etw.Inicio_Tareas_Workflow_id_Tarea = @TaskId",
            "AND etw.FECHA_FIN IS NULL",
            "AND etw.ESTADO_TAREA = 0"
        };
        if (requireSelection)
            conditions.Insert(1, "AND etw.FECHA_SELECCION IS NOT NULL");

        return WorkflowPreviewQuery.ReadAsync<WorkflowPreviewTaskRow>(crud, new QueryOptions
        {
            DefaultAlias = workflowAlias,
            TableName = $"{dialect.WorkflowCrudTable("estados_tarea_workflow")} etw",
            RawSelect = "etw.id_Estado AS StateId, etw.Inicio_Tareas_Workflow_id_Tarea AS TaskId, etw.Inicio_Tareas_Workflow_Rutas_Workflow_id_Ruta AS RouteId, rw.NOMBRE_RUTA AS RouteName, etw.Id_Actividad AS ActivityId, law.NOMBRE_ACTIVIDAD AS ActivityName, etw.Id_Usuario AS WorkflowUserId, etw.ID_FLUJO_TRABAJO AS FlowId, etw.ID_ACTIVIDAD_FLUJO_TRABAJO AS FlowActivityId, etw.ID_USUARIO_WORKFLOW_FLUJO_TRABAJO AS FlowWorkflowUserId",
            Joins =
            [
                $"INNER JOIN {dialect.WorkflowCrudTable("rutas_workflow")} rw ON rw.ID_RUTA = etw.Inicio_Tareas_Workflow_Rutas_Workflow_id_Ruta",
                $"INNER JOIN {dialect.WorkflowCrudTable("listado_actividades_workflow")} law ON law.ID_ACTIVIDAD = etw.Id_Actividad AND law.RUTAS_WORKFLOW_ID_RUTA = etw.Inicio_Tareas_Workflow_Rutas_Workflow_id_Ruta"
            ],
            RawConditions = conditions,
            RawParameters = new() { ["TaskId"] = taskId },
            OrderByFields = [new OrderByField { Column = "id_Estado", Direction = "DESC" }],
            Limit = 2
        }, cancellationToken);
    }

    public Task<IReadOnlyList<WorkflowPreviewSourceRow>> ResolveConnectorSourceAsync(
        long taskId,
        string routeName,
        string workflowAlias,
        CancellationToken cancellationToken)
    {
        if (taskId <= 0) throw new ArgumentOutOfRangeException(nameof(taskId));
        ArgumentException.ThrowIfNullOrWhiteSpace(workflowAlias);
        if (!SafeIdentifier().IsMatch(routeName))
            throw new InvalidOperationException("Workflow route metadata is not allowlisted.");

        return WorkflowPreviewQuery.ReadAsync<WorkflowPreviewSourceRow>(crud, new QueryOptions
        {
            DefaultAlias = workflowAlias,
            TableName = dialect.WorkflowCrudTable($"DAT_ADIC_TAR{routeName}"),
            RawSelect = "FLUJO_TRABAJO_WF AS FlowId",
            Filters = new() { ["INICIO_TAREAS_WORKFLOW_ID_TAREA"] = taskId },
            Limit = 2
        }, cancellationToken);
    }
}

public sealed class WorkflowConnectorPreviewRepository(
    IDapperCrudEngine crud,
    IWorkflowDatabaseDialect dialect) : IWorkflowConnectorPreviewRepository
{
    private readonly ITransitionConnectorRepository repository = new TransitionConnectorRepository(crud, dialect);

    public async Task<IReadOnlyList<WorkflowPreviewRouteConnectorRow>> FindRouteAsync(
        int routeId, int sourceActivityId, int workflowGroupId, string workflowAlias, CancellationToken cancellationToken)
    {
        var rows = await repository.GetRouteConnectorsAsync(routeId, sourceActivityId, workflowGroupId, workflowAlias, cancellationToken);
        return rows.Select(row => new WorkflowPreviewRouteConnectorRow
        {
            ConnectorId = row.id_actividades_disponibles_envio,
            DestinationActivityId = checked((int)row.Id_Actividad_Siguiente),
            DestinationActivityName = row.DestinationActivityName ?? string.Empty,
            SendsEmail = row.Estado_evia_correo, RequiresAuthorization = row.Estado_soicita_autorizacion,
            RequiresDigitalSignatureAuthorization = row.Estado_soicita_autorizacion_firma_digital,
            CopiesStructure = row.Estado_copia_estructura, AssignsCaseFile = row.Estado_asigna_expediente,
            RequiresDigitalSignature = row.estado_firma_digital, ValidatesBalancing = row.estado_valida_balanceo
        }).ToArray();
    }

    public async Task<IReadOnlyList<WorkflowPreviewFlowConnectorRow>> FindFlowAsync(
        int workflowId, int sourceFlowActivityId, int workflowUserId, string workflowAlias, CancellationToken cancellationToken)
    {
        var rows = await repository.GetFlowConnectorsAsync(workflowId, sourceFlowActivityId, workflowUserId, workflowAlias, cancellationToken);
        return rows.Select(row => new WorkflowPreviewFlowConnectorRow
        {
            ConnectorId = row.ID_REGISTRO_ACTIVIDAD_ENVIO, DestinationActivityId = row.ID_ACTIVIDAD_DESTINO,
            DestinationActivityName = row.DestinationActivityName ?? string.Empty,
            SendsEmail = row.Estado_evia_correo, RequiresAuthorization = row.Estado_soicita_autorizacion,
            RequiresDigitalSignatureAuthorization = row.Estado_soicita_autorizacion_firma_digital,
            CopiesStructure = row.Estado_copia_estructura, AssignsCaseFile = row.Estado_asigna_expediente,
            RequiresDigitalSignature = row.estado_firma_digital, ValidatesBalancing = row.estado_valida_balanceo,
            CopiesCompleteStructure = row.Estado_copia_estructura_total
        }).ToArray();
    }
}


internal static class WorkflowPreviewQuery
{
    public static async Task<IReadOnlyList<T>> ReadAsync<T>(
        IDapperCrudEngine crud,
        QueryOptions options,
        CancellationToken cancellationToken) where T : class
    {
        cancellationToken.ThrowIfCancellationRequested();
        var result = await crud.GetAllAsync<T>(options).ConfigureAwait(false);
        cancellationToken.ThrowIfCancellationRequested();
        if (!result.Success)
            throw WorkflowPersistenceFailure.From(result, typeof(T) == typeof(WorkflowPreviewTaskRow)
                ? WorkflowFailureOperation.ReadTask : WorkflowFailureOperation.ReadIdentity);
        return result.Data.ToArray();
    }
}
