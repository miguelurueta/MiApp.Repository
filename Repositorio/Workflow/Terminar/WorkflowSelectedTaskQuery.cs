using MiApp.Repository.DataAccess;

namespace MiApp.Repository.Repositorio.Workflow.Terminar;

/// <summary>Single selected-active state query for manual preview and preparation projections.</summary>
internal static class WorkflowSelectedTaskQuery
{
    public static QueryOptions Create(long taskId, string workflowAlias, IWorkflowDatabaseDialect dialect)
    {
        if (taskId <= 0) throw new ArgumentOutOfRangeException(nameof(taskId));
        ArgumentException.ThrowIfNullOrWhiteSpace(workflowAlias);
        return new QueryOptions
        {
            DefaultAlias = workflowAlias,
            TableName = $"{dialect.WorkflowCrudTable("estados_tarea_workflow")} etw",
            RawSelect = "etw.id_Estado AS StateId, etw.Inicio_Tareas_Workflow_id_Tarea AS TaskId, etw.Inicio_Tareas_Workflow_Rutas_Workflow_id_Ruta AS RouteId, rw.NOMBRE_RUTA AS RouteName, etw.Id_Actividad AS ActivityId, law.NOMBRE_ACTIVIDAD AS ActivityName, etw.Id_Usuario AS WorkflowUserId, etw.ID_FLUJO_TRABAJO AS FlowId, etw.ID_ACTIVIDAD_FLUJO_TRABAJO AS FlowActivityId, etw.ID_USUARIO_WORKFLOW_FLUJO_TRABAJO AS FlowWorkflowUserId, etw.ESTADO_RECUPERACION_FLUJO_TRABAJO AS RecoveryState, etw.ESTADO_ACTIVIDA_MODULO_RAD AS RadicacionActivityState, etw.ESTADO_PRIORIDAD AS StatePriority, itw.id_dat_ext AS DataExtensionId",
            Joins =
            [
                $"INNER JOIN {dialect.WorkflowCrudTable("rutas_workflow")} rw ON rw.ID_RUTA = etw.Inicio_Tareas_Workflow_Rutas_Workflow_id_Ruta",
                $"INNER JOIN {dialect.WorkflowCrudTable("listado_actividades_workflow")} law ON law.ID_ACTIVIDAD = etw.Id_Actividad AND law.RUTAS_WORKFLOW_ID_RUTA = etw.Inicio_Tareas_Workflow_Rutas_Workflow_id_Ruta",
                $"INNER JOIN {dialect.WorkflowCrudTable("inicio_tareas_workflow")} itw ON itw.id_Tarea = etw.Inicio_Tareas_Workflow_id_Tarea AND itw.Rutas_Workflow_id_Ruta = etw.Inicio_Tareas_Workflow_Rutas_Workflow_id_Ruta"
            ],
            RawConditions =
            [
                "AND etw.Inicio_Tareas_Workflow_id_Tarea = @TaskId",
                "AND etw.FECHA_SELECCION IS NOT NULL",
                "AND etw.FECHA_FIN IS NULL",
                "AND etw.ESTADO_TAREA = 0"
            ],
            RawParameters = new() { ["TaskId"] = taskId },
            OrderByFields = [new OrderByField { Column = "id_Estado", Direction = "DESC" }],
            // A second row is evidence of ambiguity, not a second selectable task.
            Limit = 2
        };
    }
}
