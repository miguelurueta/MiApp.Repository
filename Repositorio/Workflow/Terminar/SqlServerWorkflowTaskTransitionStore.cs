using Dapper;
using MiApp.Models.Models.Workflow.Terminar;

namespace MiApp.Repository.Repositorio.Workflow.Terminar;

public sealed class SqlServerWorkflowTaskLockReader : IWorkflowTaskLockReader
{
    private const int ActiveTaskState = 0;

    public async Task<IReadOnlyList<WorkflowLockedActiveTask>> LockActiveAsync(long taskId, WorkflowTransitionScope scope, CancellationToken cancellationToken)
    {
        var rows = await scope.Connection.QueryAsync<WorkflowLockedActiveTask>(new CommandDefinition("""
            SELECT TOP (2) id_Estado StateId,Inicio_Tareas_Workflow_id_Tarea TaskId,Inicio_Tareas_Workflow_Rutas_Workflow_id_Ruta RouteId,Id_Actividad ActivityId,Id_Usuario WorkflowUserId,ID_FLUJO_TRABAJO FlowId,ID_ACTIVIDAD_FLUJO_TRABAJO FlowActivityId,ID_USUARIO_WORKFLOW_FLUJO_TRABAJO FlowWorkflowUserId,Fecha_Inicio StartedAt,Fecha_Seleccion SelectedAt,Estado_Prioridad Priority
            FROM [wf].[estados_tarea_workflow] WITH (UPDLOCK,HOLDLOCK,ROWLOCK)
            WHERE Inicio_Tareas_Workflow_id_Tarea=@TaskId AND FECHA_FIN IS NULL AND ESTADO_TAREA=@ActiveTaskState
            ORDER BY id_Estado DESC;
            """, new { TaskId = taskId, ActiveTaskState }, scope.Transaction, cancellationToken: cancellationToken));
        return rows.ToArray();
    }
}
