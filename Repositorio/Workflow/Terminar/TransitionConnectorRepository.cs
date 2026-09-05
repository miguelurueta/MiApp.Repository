using MiApp.Models.Models.Workflow.Terminar;
using MiApp.Repository.DataAccess;

namespace MiApp.Repository.Repositorio.Workflow.Terminar;

public interface ITransitionConnectorRepository
{
    Task<IReadOnlyList<RouteTransitionConnectorRecord>> GetRouteConnectorsAsync(
        int routeId,
        int sourceActivityId,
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
        string? workflowAlias,
        CancellationToken cancellationToken)
    {
        if (routeId <= 0 || sourceActivityId <= 0)
        {
            return [];
        }

        var result = await QueryAsync<RouteTransitionConnectorRecord>(new QueryOptions
        {
            DefaultAlias = workflowAlias ?? string.Empty,
            TableName = dialect.WorkflowCrudTable("actividades_disponibles_envio"),
            Columns = RouteColumns,
            Filters = new()
            {
                ["id_Ruta"] = routeId,
                ["Listado_Actividades_Workflow_Id_Actividad"] = sourceActivityId
            },
            Limit = 2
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
            TableName = dialect.WorkflowCrudTable("wf_registro_conectores_actividades_envio_flujo_trabajo"),
            Columns = FlowColumns,
            Filters = new()
            {
                ["wf_flujos_trabajo_ID_WF_FLUJOS_TRABAJO"] = workflowId,
                ["IDENT_ACTIVIDAD_FLUJO_TRAB_FUENTE"] = sourceFlowActivityId
            },
            RawConditions = ["AND (ID_USUARIO_WORKFLOW_FUENTE IS NULL OR ID_USUARIO_WORKFLOW_FUENTE = @WorkflowUserId)"],
            RawParameters = new() { ["WorkflowUserId"] = workflowUserId },
            Limit = 2
        }, cancellationToken).ConfigureAwait(false);
    }

    private async Task<IReadOnlyList<T>> QueryAsync<T>(QueryOptions options, CancellationToken cancellationToken) where T : class
    {
        cancellationToken.ThrowIfCancellationRequested();
        var result = await crud.GetAllAsync<T>(options).ConfigureAwait(false);
        cancellationToken.ThrowIfCancellationRequested();
        if (!result.Success) throw new InvalidOperationException("The Workflow connector query failed.");
        return result.Data.ToArray();
    }

    private static readonly List<string> RouteColumns =
    ["Id_Actividad_Siguiente", "Listado_Actividades_Workflow_Id_Actividad", "id_Ruta", "Prioridad_Actividad", "Ienti_Grafica_Actividad", "id_actividades_disponibles_envio", "Estado_evia_correo", "Estado_soicita_autorizacion", "Estado_soicita_autorizacion_firma_digital", "Estado_copia_estructura", "Estado_asigna_expediente", "estado_firma_digital", "estado_valida_balanceo"];

    private static readonly List<string> FlowColumns =
    ["ID_REGISTRO_ACTIVIDAD_ENVIO", "wf_flujos_trabajo_ID_WF_FLUJOS_TRABAJO", "ID_ACTIVIDAD_FUENTE", "ID_ACTIVIDAD_DESTINO", "IDENT_ACTIVIDAD_FLUJO_TRAB_FUENTE", "IDENT_ACTIVIDAD_FLUJO_TRAB_DESTINO", "ID_USUARIO_WORKFLOW_FUENTE", "ID_USUARIO_WORKFLOW_DESTINO", "Estado_evia_correo", "Estado_soicita_autorizacion", "Estado_soicita_autorizacion_firma_digital", "Estado_copia_estructura", "Estado_asigna_expediente", "estado_firma_digital", "estado_valida_balanceo", "Estado_copia_estructura_total"];
}
