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
    [GeneratedRegex("^[A-Za-z_][A-Za-z0-9_]*$", RegexOptions.CultureInvariant)]
    private static partial Regex SafeIdentifier();

    public Task<IReadOnlyList<WorkflowPreviewTaskRow>> FindSelectedActiveAsync(
        long taskId,
        string workflowAlias,
        CancellationToken cancellationToken)
    {
        if (taskId <= 0) throw new ArgumentOutOfRangeException(nameof(taskId));
        ArgumentException.ThrowIfNullOrWhiteSpace(workflowAlias);

        return FindActiveCoreAsync(taskId, workflowAlias, requireSelection: true, cancellationToken);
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
    public Task<IReadOnlyList<WorkflowPreviewRouteConnectorRow>> FindRouteAsync(
        int routeId,
        int sourceActivityId,
        int workflowGroupId,
        string workflowAlias,
        CancellationToken cancellationToken)
    {
        if (routeId <= 0 || sourceActivityId <= 0 || workflowGroupId <= 0)
            throw new ArgumentOutOfRangeException(nameof(routeId));
        ArgumentException.ThrowIfNullOrWhiteSpace(workflowAlias);

        return WorkflowPreviewQuery.ReadAsync<WorkflowPreviewRouteConnectorRow>(crud, new QueryOptions
        {
            DefaultAlias = workflowAlias,
            TableName = $"{dialect.WorkflowCrudTable("grupos_workflow")} origen",
            RawSelect = "conector.id_actividades_disponibles_envio AS ConnectorId, destino.ID_ACTIVIDAD AS DestinationActivityId, destino.NOMBRE_ACTIVIDAD AS DestinationActivityName, conector.Estado_evia_correo AS SendsEmail, conector.Estado_soicita_autorizacion AS RequiresAuthorization, conector.Estado_soicita_autorizacion_firma_digital AS RequiresDigitalSignatureAuthorization, conector.Estado_copia_estructura AS CopiesStructure, conector.Estado_asigna_expediente AS AssignsCaseFile, conector.estado_firma_digital AS RequiresDigitalSignature, conector.estado_valida_balanceo AS ValidatesBalancing",
            Joins =
            [
                $"INNER JOIN {dialect.WorkflowCrudTable("actividades_disponibles_envio")} conector ON conector.Listado_Actividades_Workflow_Id_Actividad = origen.ID_ACTIVIDAD",
                $"INNER JOIN {dialect.WorkflowCrudTable("listado_actividades_workflow")} destino ON destino.ID_ACTIVIDAD = conector.Id_Actividad_Siguiente"
            ],
            RawConditions =
            [
                "AND origen.ID_GRUPO = @WorkflowGroupId",
                "AND origen.ID_ACTIVIDAD = @SourceActivityId",
                "AND conector.id_Ruta = @RouteId",
                "AND destino.RUTAS_WORKFLOW_ID_RUTA = @RouteId"
            ],
            RawParameters = new()
            {
                ["WorkflowGroupId"] = workflowGroupId,
                ["SourceActivityId"] = sourceActivityId,
                ["RouteId"] = routeId
            },
            OrderByFields = [new OrderByField { Column = "ConnectorId", Direction = "ASC" }]
        }, cancellationToken);
    }

    public Task<IReadOnlyList<WorkflowPreviewFlowConnectorRow>> FindFlowAsync(
        int workflowId,
        int sourceFlowActivityId,
        int workflowUserId,
        string workflowAlias,
        CancellationToken cancellationToken)
    {
        if (workflowId <= 0 || sourceFlowActivityId <= 0 || workflowUserId <= 0)
            throw new ArgumentOutOfRangeException(nameof(workflowId));
        ArgumentException.ThrowIfNullOrWhiteSpace(workflowAlias);

        return WorkflowPreviewQuery.ReadAsync<WorkflowPreviewFlowConnectorRow>(crud, new QueryOptions
        {
            DefaultAlias = workflowAlias,
            TableName = $"{dialect.WorkflowCrudTable("wf_registro_conectores_actividades_envio_flujo_trabajo")} conector",
            RawSelect = "conector.ID_REGISTRO_ACTIVIDAD_ENVIO AS ConnectorId, destino.listado_actividades_workflow_id_Actividad AS DestinationActivityId, actividad.NOMBRE_ACTIVIDAD AS DestinationActivityName, conector.Estado_evia_correo AS SendsEmail, conector.Estado_soicita_autorizacion AS RequiresAuthorization, conector.Estado_soicita_autorizacion_firma_digital AS RequiresDigitalSignatureAuthorization, conector.Estado_copia_estructura AS CopiesStructure, conector.Estado_asigna_expediente AS AssignsCaseFile, conector.estado_firma_digital AS RequiresDigitalSignature, conector.estado_valida_balanceo AS ValidatesBalancing, conector.Estado_copia_estructura_total AS CopiesCompleteStructure",
            Joins =
            [
                $"INNER JOIN {dialect.WorkflowCrudTable("wf_registro_actividaes_flujos_trabajo")} destino ON destino.ID_REGISTRO_ACTIVIDAD_FLUJO_TRABAJO = conector.IDENT_ACTIVIDAD_FLUJO_TRAB_DESTINO AND destino.wf_flujos_trabajo_ID_WF_FLUJOS_TRABAJO = conector.wf_flujos_trabajo_ID_WF_FLUJOS_TRABAJO",
                $"INNER JOIN {dialect.WorkflowCrudTable("listado_actividades_workflow")} actividad ON actividad.ID_ACTIVIDAD = destino.listado_actividades_workflow_id_Actividad"
            ],
            RawConditions =
            [
                "AND conector.wf_flujos_trabajo_ID_WF_FLUJOS_TRABAJO = @WorkflowId",
                "AND conector.IDENT_ACTIVIDAD_FLUJO_TRAB_FUENTE = @SourceFlowActivityId",
                "AND (conector.ID_USUARIO_WORKFLOW_FUENTE IS NULL OR conector.ID_USUARIO_WORKFLOW_FUENTE = 0 OR conector.ID_USUARIO_WORKFLOW_FUENTE = @WorkflowUserId)"
            ],
            RawParameters = new()
            {
                ["WorkflowId"] = workflowId,
                ["SourceFlowActivityId"] = sourceFlowActivityId,
                ["WorkflowUserId"] = workflowUserId
            },
            OrderByFields = [new OrderByField { Column = "ConnectorId", Direction = "ASC" }]
        }, cancellationToken);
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
            throw new InvalidOperationException("A Workflow preview read failed.");
        return result.Data.ToArray();
    }
}
