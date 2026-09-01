using System.Data;
using Dapper;

namespace MiApp.Repository.Repositorio.Workflow.Terminar;

/// <summary>
/// Server-resolved successor instruction. It is never bound from an HTTP
/// request: route, activity and assignee originate in the approved connector.
/// </summary>
public sealed record TrustedWorkflowSuccessorInstruction(
    int RouteId,
    int ActivityId,
    int WorkflowUserId,
    int FlowId,
    int FlowActivityId,
    int FlowWorkflowUserId,
    int RecoveryState,
    int RadicacionActivityState,
    int DataExtensionId);

public interface IWorkflowSuccessorTaskStore
{
    Task<long> InsertStartAsync(
        TrustedWorkflowSuccessorInstruction instruction,
        WorkflowTransitionScope scope,
        CancellationToken cancellationToken);

    Task<int> InsertActiveStateAsync(
        long successorTaskId,
        TrustedWorkflowSuccessorInstruction instruction,
        WorkflowTransitionScope scope,
        CancellationToken cancellationToken);
}

public interface IWorkflowSuccessorTaskRepository
{
    Task<long> CreateAsync(
        TrustedWorkflowSuccessorInstruction instruction,
        WorkflowTransitionScope scope,
        CancellationToken cancellationToken);
}

/// <summary>
/// Creates one Normal successor through the caller-owned transaction. It has
/// no connection factory and consequently cannot commit independently.
/// </summary>
public sealed class WorkflowSuccessorTaskRepository : IWorkflowSuccessorTaskRepository
{
    private readonly IWorkflowSuccessorTaskStore _store;

    public WorkflowSuccessorTaskRepository(IWorkflowSuccessorTaskStore store)
    {
        _store = store;
    }

    public async Task<long> CreateAsync(
        TrustedWorkflowSuccessorInstruction instruction,
        WorkflowTransitionScope scope,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(instruction);
        ArgumentNullException.ThrowIfNull(scope);

        if (instruction.RouteId <= 0
            || instruction.ActivityId <= 0
            || instruction.WorkflowUserId <= 0
            || instruction.FlowId < 0
            || instruction.FlowActivityId < 0
            || instruction.FlowWorkflowUserId < 0
            || instruction.DataExtensionId < 0)
        {
            throw new ArgumentOutOfRangeException(nameof(instruction));
        }

        var successorTaskId = await _store.InsertStartAsync(instruction, scope, cancellationToken)
            .ConfigureAwait(false);
        if (successorTaskId <= 0)
        {
            throw new InvalidOperationException("The workflow successor must have a persistent task identifier.");
        }

        var affectedRows = await _store.InsertActiveStateAsync(
                successorTaskId,
                instruction,
                scope,
                cancellationToken)
            .ConfigureAwait(false);
        if (affectedRows != 1)
        {
            throw new InvalidOperationException("The workflow successor must create exactly one active state.");
        }

        return successorTaskId;
    }
}

public sealed class MySqlWorkflowSuccessorTaskStore : IWorkflowSuccessorTaskStore
{
    public async Task<long> InsertStartAsync(
        TrustedWorkflowSuccessorInstruction instruction,
        WorkflowTransitionScope scope,
        CancellationToken cancellationToken)
    {
        var affectedRows = await scope.Connection.ExecuteAsync(new CommandDefinition(
            """
            INSERT INTO inicio_tareas_workflow
            (
                Rutas_Workflow_id_Ruta,
                Fecha_Ini_Workflow,
                Flag_sistema,
                id_dat_ext
            )
            VALUES
            (
                @RouteId,
                @CreatedAt,
                1,
                @DataExtensionId
            );
            """,
            new { instruction.RouteId, instruction.DataExtensionId, CreatedAt = DateTime.UtcNow },
            scope.Transaction,
            cancellationToken: cancellationToken)).ConfigureAwait(false);
        if (affectedRows != 1)
        {
            throw new InvalidOperationException("The workflow successor start must affect exactly one row.");
        }

        return await scope.Connection.QuerySingleAsync<long>(new CommandDefinition(
            "SELECT LAST_INSERT_ID();",
            transaction: scope.Transaction,
            cancellationToken: cancellationToken)).ConfigureAwait(false);
    }

    public Task<int> InsertActiveStateAsync(
        long successorTaskId,
        TrustedWorkflowSuccessorInstruction instruction,
        WorkflowTransitionScope scope,
        CancellationToken cancellationToken) =>
        scope.Connection.ExecuteAsync(new CommandDefinition(
            """
            INSERT INTO estados_tarea_workflow
            (
                Inicio_Tareas_Workflow_Rutas_Workflow_id_Ruta,
                Inicio_Tareas_Workflow_id_Tarea,
                Id_Actividad,
                FECHA_INICIO,
                ESTADO_PRIORIDAD,
                ESTADO_TAREA,
                Id_Usuario,
                ID_FLUJO_TRABAJO,
                ID_ACTIVIDAD_FLUJO_TRABAJO,
                ID_USUARIO_WORKFLOW_FLUJO_TRABAJO,
                ESTADO_RECUPERACION_FLUJO_TRABAJO,
                ESTADO_ACTIVIDA_MODULO_RAD
            )
            VALUES
            (
                @RouteId,
                @SuccessorTaskId,
                @ActivityId,
                @CreatedAt,
                0,
                0,
                @WorkflowUserId,
                @FlowId,
                @FlowActivityId,
                @FlowWorkflowUserId,
                @RecoveryState,
                @RadicacionActivityState
            );
            """,
            new
            {
                SuccessorTaskId = successorTaskId,
                instruction.RouteId,
                instruction.ActivityId,
                instruction.WorkflowUserId,
                instruction.FlowId,
                instruction.FlowActivityId,
                instruction.FlowWorkflowUserId,
                instruction.RecoveryState,
                instruction.RadicacionActivityState,
                CreatedAt = DateTime.UtcNow
            },
            scope.Transaction,
            cancellationToken: cancellationToken));
}
