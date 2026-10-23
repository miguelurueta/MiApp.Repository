using MiApp.Models.Models.Workflow.Terminar;
using MiApp.Repository.DataAccess;

namespace MiApp.Repository.Repositorio.Workflow.Terminar;

public interface ITransitionConnectorRepository
{
    Task<IReadOnlyList<RouteTransitionConnectorRecord>> GetRouteConnectorsAsync(
        int routeId,
        int sourceActivityId,
        int workflowGroupId,
        string? workflowAlias,
        CancellationToken cancellationToken);

    Task<IReadOnlyList<FlowTransitionConnectorRecord>> GetFlowConnectorsAsync(
        int workflowId,
        int sourceFlowActivityId,
        int workflowUserId,
        string? workflowAlias,
        CancellationToken cancellationToken);
}

/// <summary>
/// Parameterized server-side connector reader. Route and Flow identifiers are
/// derived from the active task; no table name or predicate comes from HTTP.
/// </summary>
public sealed class TransitionConnectorRepository(
    IDapperCrudEngine crud,
    IWorkflowDatabaseDialect dialect)
    : ITransitionConnectorRepository
{
    public async Task<IReadOnlyList<RouteTransitionConnectorRecord>> GetRouteConnectorsAsync(
        int routeId,
        int sourceActivityId,
        int workflowGroupId,
        string? workflowAlias,
        CancellationToken cancellationToken)
    {
        if (routeId <= 0 || sourceActivityId <= 0 || workflowGroupId <= 0)
        {
            return [];
        }

        var result = await QueryAsync<RouteTransitionConnectorRecord>(new QueryOptions
        {
            DefaultAlias = workflowAlias ?? string.Empty,
            TableName = $"{dialect.WorkflowCrudTable("actividades_disponibles_envio")} conector",
            RawSelect = string.Join(", ", RouteColumns.Select(x => $"conector.{x}")) + ", destino.NOMBRE_ACTIVIDAD AS DestinationActivityName",
            Joins =
            [
                $"INNER JOIN {dialect.WorkflowCrudTable("grupos_workflow")} origen ON origen.ID_ACTIVIDAD = conector.Listado_Actividades_Workflow_Id_Actividad",
                $"INNER JOIN {dialect.WorkflowCrudTable("listado_actividades_workflow")} destino ON destino.ID_ACTIVIDAD = conector.Id_Actividad_Siguiente"
            ],
            RawConditions =
            [
                "AND conector.id_Ruta = @RouteId",
                "AND conector.Listado_Actividades_Workflow_Id_Actividad = @SourceActivityId",
                "AND origen.ID_GRUPO = @WorkflowGroupId",
                "AND origen.ID_ACTIVIDAD = @SourceActivityId",
                "AND destino.RUTAS_WORKFLOW_ID_RUTA = @RouteId"
            ],
            RawParameters = new()
            {
                ["RouteId"] = routeId,
                ["SourceActivityId"] = sourceActivityId,
                ["WorkflowGroupId"] = workflowGroupId
            }
        }, cancellationToken).ConfigureAwait(false);
        return result;
    }

    public async Task<IReadOnlyList<FlowTransitionConnectorRecord>> GetFlowConnectorsAsync(
        int workflowId,
        int sourceFlowActivityId,
        int workflowUserId,
        string? workflowAlias,
        CancellationToken cancellationToken)
    {
        if (workflowId <= 0 || sourceFlowActivityId <= 0 || workflowUserId <= 0)
        {
            return [];
        }

        return await QueryAsync<FlowTransitionConnectorRecord>(new QueryOptions
        {
            DefaultAlias = workflowAlias ?? string.Empty,
            TableName = $"{dialect.WorkflowCrudTable("wf_registro_conectores_actividades_envio_flujo_trabajo")} conector",
            RawSelect = string.Join(", ", FlowColumns.Select(x => $"conector.{x}")) + ", actividad.NOMBRE_ACTIVIDAD AS DestinationActivityName",
            Joins =
            [
                $"INNER JOIN {dialect.WorkflowCrudTable("wf_registro_actividaes_flujos_trabajo")} destino ON destino.ID_REGISTRO_ACTIVIDAD_FLUJO_TRABAJO = conector.IDENT_ACTIVIDAD_FLUJO_TRAB_DESTINO AND destino.wf_flujos_trabajo_ID_WF_FLUJOS_TRABAJO = conector.wf_flujos_trabajo_ID_WF_FLUJOS_TRABAJO AND destino.listado_actividades_workflow_Id_Actividad = conector.ID_ACTIVIDAD_DESTINO",
                $"INNER JOIN {dialect.WorkflowCrudTable("listado_actividades_workflow")} actividad ON actividad.ID_ACTIVIDAD = destino.listado_actividades_workflow_Id_Actividad"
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
            }
        }, cancellationToken).ConfigureAwait(false);
    }

    private async Task<IReadOnlyList<T>> QueryAsync<T>(QueryOptions options, CancellationToken cancellationToken) where T : class
    {
        cancellationToken.ThrowIfCancellationRequested();
        var result = await crud.GetAllAsync<T>(options).ConfigureAwait(false);
        cancellationToken.ThrowIfCancellationRequested();
        if (!result.Success) throw WorkflowPersistenceFailure.From(result, WorkflowFailureOperation.ReadConnectors);
        return result.Data.ToArray();
    }

    private static readonly List<string> RouteColumns =
    ["Id_Actividad_Siguiente", "Listado_Actividades_Workflow_Id_Actividad", "id_Ruta", "Prioridad_Actividad", "Ienti_Grafica_Actividad", "id_actividades_disponibles_envio", "Estado_evia_correo", "Estado_soicita_autorizacion", "Estado_soicita_autorizacion_firma_digital", "Estado_copia_estructura", "Estado_asigna_expediente", "estado_firma_digital", "estado_valida_balanceo"];

    private static readonly List<string> FlowColumns =
    ["ID_REGISTRO_ACTIVIDAD_ENVIO", "wf_flujos_trabajo_ID_WF_FLUJOS_TRABAJO", "ID_ACTIVIDAD_FUENTE", "ID_ACTIVIDAD_DESTINO", "IDENT_ACTIVIDAD_FLUJO_TRAB_FUENTE", "IDENT_ACTIVIDAD_FLUJO_TRAB_DESTINO", "ID_USUARIO_WORKFLOW_FUENTE", "ID_USUARIO_WORKFLOW_DESTINO", "Estado_evia_correo", "Estado_soicita_autorizacion", "Estado_soicita_autorizacion_firma_digital", "Estado_copia_estructura", "Estado_asigna_expediente", "estado_firma_digital", "estado_valida_balanceo", "Estado_copia_estructura_total"];
}
