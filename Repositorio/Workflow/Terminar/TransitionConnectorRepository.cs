using MiApp.Models.Models.Workflow.Terminar;
using MiApp.Repository.DataAccess;

namespace MiApp.Repository.Repositorio.Workflow.Terminar;

public interface ITransitionConnectorRepository
{
    Task<IReadOnlyList<RouteTransitionConnectorRecord>> GetRouteConnectorsAsync(
        int routeId,
        int sourceActivityId,
        string? defaultAlias,
        CancellationToken cancellationToken);

    Task<IReadOnlyList<FlowTransitionConnectorRecord>> GetFlowConnectorsAsync(
        int workflowId,
        int sourceFlowActivityId,
        int userId,
        string? defaultAlias,
        CancellationToken cancellationToken);
}

public sealed class TransitionConnectorRepository(IDapperCrudEngine engine) : ITransitionConnectorRepository
{
    private static readonly List<string> RouteColumns =
    [
        "Id_Actividad_Siguiente", "Listado_Actividades_Workflow_Id_Actividad", "id_Ruta",
        "Prioridad_Actividad", "Ienti_Grafica_Actividad", "id_actividades_disponibles_envio",
        "Estado_evia_correo", "Estado_soicita_autorizacion",
        "Estado_soicita_autorizacion_firma_digital", "Estado_copia_estructura",
        "Estado_asigna_expediente", "estado_firma_digital", "estado_valida_balanceo"
    ];

    private static readonly List<string> FlowColumns =
    [
        "ID_REGISTRO_ACTIVIDAD_ENVIO", "wf_flujos_trabajo_ID_WF_FLUJOS_TRABAJO",
        "ID_ACTIVIDAD_FUENTE", "ID_ACTIVIDAD_DESTINO", "IDENT_ACTIVIDAD_FLUJO_TRAB_FUENTE",
        "IDENT_ACTIVIDAD_FLUJO_TRAB_DESTINO", "ID_USUARIO_WORKFLOW_FUENTE",
        "ID_USUARIO_WORKFLOW_DESTINO", "Estado_evia_correo", "Estado_soicita_autorizacion",
        "Estado_soicita_autorizacion_firma_digital", "Estado_copia_estructura",
        "Estado_asigna_expediente", "estado_firma_digital", "estado_valida_balanceo",
        "Estado_copia_estructura_total"
    ];

    public async Task<IReadOnlyList<RouteTransitionConnectorRecord>> GetRouteConnectorsAsync(
        int routeId,
        int sourceActivityId,
        string? defaultAlias,
        CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        if (routeId <= 0 || sourceActivityId <= 0) return [];

        var result = await engine.GetAllAsync<RouteTransitionConnectorRecord>(new QueryOptions
        {
            TableName = "actividades_disponibles_envio",
            Columns = RouteColumns,
            Filters = new Dictionary<string, object>
            {
                ["id_Ruta"] = routeId,
                ["Listado_Actividades_Workflow_Id_Actividad"] = sourceActivityId
            },
            DefaultAlias = defaultAlias?.Trim() ?? string.Empty,
            OrderByFields = [new OrderByField { Column = "Prioridad_Actividad", Direction = "ASC" }]
        });
        cancellationToken.ThrowIfCancellationRequested();
        return result.Success ? result.Data?.ToList() ?? [] : [];
    }

    public async Task<IReadOnlyList<FlowTransitionConnectorRecord>> GetFlowConnectorsAsync(
        int workflowId,
        int sourceFlowActivityId,
        int userId,
        string? defaultAlias,
        CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        if (workflowId <= 0 || sourceFlowActivityId <= 0 || userId <= 0) return [];

        var result = await engine.GetAllAsync<FlowTransitionConnectorRecord>(new QueryOptions
        {
            TableName = "wf_registro_conectores_actividades_envio_flujo_trabajo",
            Columns = FlowColumns,
            Filters = new Dictionary<string, object>
            {
                ["wf_flujos_trabajo_ID_WF_FLUJOS_TRABAJO"] = workflowId,
                ["IDENT_ACTIVIDAD_FLUJO_TRAB_FUENTE"] = sourceFlowActivityId
            },
            RawConditions = ["AND (ID_USUARIO_WORKFLOW_FUENTE IS NULL OR ID_USUARIO_WORKFLOW_FUENTE = @UserId)"],
            RawParameters = new Dictionary<string, object> { ["UserId"] = userId },
            DefaultAlias = defaultAlias?.Trim() ?? string.Empty,
            OrderByFields = [new OrderByField { Column = "ID_REGISTRO_ACTIVIDAD_ENVIO", Direction = "ASC" }]
        });
        cancellationToken.ThrowIfCancellationRequested();
        return result.Success ? result.Data?.ToList() ?? [] : [];
    }
}
