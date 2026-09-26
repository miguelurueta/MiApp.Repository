using System.Data;
using Dapper;

namespace MiApp.Repository.Repositorio.Workflow.Terminar;

public enum WorkflowTaskLockResolution
{
    Acquired = 1,
    NotFoundOrInactive = 2,
    TokenConflict = 3
}

public enum WorkflowTaskCloseResolution
{
    Closed = 1,
    ConcurrencyConflict = 2
}

/// <summary>
/// Trusted state read under the transition transaction lock. StateId is the
/// persisted numeric token used to reject stale transition requests.
/// </summary>
public sealed record WorkflowLockedActiveTask
{
    public WorkflowLockedActiveTask()
    {
    }

    public WorkflowLockedActiveTask(
        long StateId,
        long TaskId,
        int RouteId,
        int ActivityId,
        int WorkflowUserId,
        int FlowId,
        int FlowActivityId,
        int FlowWorkflowUserId,
        DateTime StartedAt,
        DateTime? SelectedAt,
        int Priority)
    {
        this.StateId = StateId;
        this.TaskId = TaskId;
        this.RouteId = RouteId;
        this.ActivityId = ActivityId;
        this.WorkflowUserId = WorkflowUserId;
        this.FlowId = FlowId;
        this.FlowActivityId = FlowActivityId;
        this.FlowWorkflowUserId = FlowWorkflowUserId;
        this.StartedAt = StartedAt;
        this.SelectedAt = SelectedAt;
        this.Priority = Priority;
    }

    public long StateId { get; set; }
    public long TaskId { get; set; }
    public int RouteId { get; set; }
    public int ActivityId { get; set; }
    public int WorkflowUserId { get; set; }
    public int FlowId { get; set; }
    public int FlowActivityId { get; set; }
    public int FlowWorkflowUserId { get; set; }
    public DateTime StartedAt { get; set; }
    public DateTime? SelectedAt { get; set; }
    public int Priority { get; set; }
}

public sealed record WorkflowTaskLockResult(
    WorkflowTaskLockResolution Resolution,
    WorkflowLockedActiveTask? Task);

public interface IWorkflowTaskTransitionStore
{
    Task<IReadOnlyList<WorkflowLockedActiveTask>> LockActiveAsync(
        long taskId,
        WorkflowTransitionScope scope,
        CancellationToken cancellationToken);

    Task<int> CloseAsync(
        WorkflowLockedActiveTask task,
        WorkflowTransitionScope scope,
        CancellationToken cancellationToken);
}

public interface IWorkflowTaskLockReader
{
    Task<IReadOnlyList<WorkflowLockedActiveTask>> LockActiveAsync(
        long taskId,
        WorkflowTransitionScope scope,
        CancellationToken cancellationToken);
}

public interface IWorkflowTaskTransitionRepository
{
    Task<WorkflowTaskLockResult> LockActiveAsync(
        long taskId,
        long expectedTokenVersion,
        WorkflowTransitionScope scope,
        CancellationToken cancellationToken);

    Task<WorkflowTaskCloseResolution> CloseAsync(
        WorkflowTaskLockResult lockedTask,
        WorkflowTransitionScope scope,
        CancellationToken cancellationToken);
}

/// <summary>
/// Enforces D-04 from the persistent task state. The service must resolve
/// authorization and connector policy before calling this repository.
/// </summary>
public sealed class WorkflowTaskTransitionRepository : IWorkflowTaskTransitionRepository
{
    private readonly IWorkflowTaskTransitionStore _store;

    public WorkflowTaskTransitionRepository(IWorkflowTaskTransitionStore store)
    {
        _store = store;
    }

    public async Task<WorkflowTaskLockResult> LockActiveAsync(
        long taskId,
        long expectedTokenVersion,
        WorkflowTransitionScope scope,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(scope);

        if (taskId <= 0 || expectedTokenVersion <= 0)
        {
            throw new ArgumentOutOfRangeException(
                taskId <= 0 ? nameof(taskId) : nameof(expectedTokenVersion));
        }

        var activeTasks = await _store.LockActiveAsync(taskId, scope, cancellationToken)
            .ConfigureAwait(false);

        if (activeTasks.Count == 0)
        {
            return new WorkflowTaskLockResult(WorkflowTaskLockResolution.NotFoundOrInactive, null);
        }

        if (activeTasks.Count != 1)
        {
            throw new InvalidOperationException(
                "A workflow transition requires exactly one active persistent task state.");
        }

        var task = activeTasks[0];
        if (task.TaskId != taskId || task.StateId != expectedTokenVersion)
        {
            return new WorkflowTaskLockResult(WorkflowTaskLockResolution.TokenConflict, null);
        }

        return new WorkflowTaskLockResult(WorkflowTaskLockResolution.Acquired, task);
    }

    public async Task<WorkflowTaskCloseResolution> CloseAsync(
        WorkflowTaskLockResult lockedTask,
        WorkflowTransitionScope scope,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(lockedTask);
        ArgumentNullException.ThrowIfNull(scope);

        if (lockedTask.Resolution != WorkflowTaskLockResolution.Acquired
            || lockedTask.Task is null)
        {
            throw new InvalidOperationException(
                "Only an acquired active workflow task can be closed.");
        }

        var affectedRows = await _store.CloseAsync(lockedTask.Task, scope, cancellationToken)
            .ConfigureAwait(false);

        return affectedRows == 1
            ? WorkflowTaskCloseResolution.Closed
            : WorkflowTaskCloseResolution.ConcurrencyConflict;
    }
}

/// <summary>
/// MySQL/Dapper implementation of the task lock and conditional close. Both
/// commands receive the shared transaction and never open a connection.
/// </summary>
public sealed class MySqlWorkflowTaskLockReader : IWorkflowTaskLockReader
{
    private const int ActiveTaskState = 0;

    public async Task<IReadOnlyList<WorkflowLockedActiveTask>> LockActiveAsync(
        long taskId,
        WorkflowTransitionScope scope,
        CancellationToken cancellationToken)
    {
        var rows = await scope.Connection.QueryAsync<WorkflowLockedActiveTask>(new CommandDefinition(
            """
            SELECT
                id_Estado AS StateId,
                Inicio_Tareas_Workflow_id_Tarea AS TaskId,
                Inicio_Tareas_Workflow_Rutas_Workflow_id_Ruta AS RouteId,
                Id_Actividad AS ActivityId,
                Id_Usuario AS WorkflowUserId,
                ID_FLUJO_TRABAJO AS FlowId,
                ID_ACTIVIDAD_FLUJO_TRABAJO AS FlowActivityId,
                ID_USUARIO_WORKFLOW_FLUJO_TRABAJO AS FlowWorkflowUserId,
                Fecha_Inicio AS StartedAt,
                Fecha_Seleccion AS SelectedAt,
                Estado_Prioridad AS Priority
            FROM estados_tarea_workflow
            WHERE Inicio_Tareas_Workflow_id_Tarea = @TaskId
              AND FECHA_SELECCION IS NOT NULL
              AND FECHA_FIN IS NULL
              AND ESTADO_TAREA = @ActiveTaskState
            ORDER BY id_Estado DESC
            LIMIT 2
            FOR UPDATE;
            """,
            new { TaskId = taskId, ActiveTaskState },
            scope.Transaction,
            cancellationToken: cancellationToken)).ConfigureAwait(false);

        return rows.ToArray();
    }

}
