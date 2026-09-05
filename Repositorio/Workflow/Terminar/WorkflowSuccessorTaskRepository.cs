namespace MiApp.Repository.Repositorio.Workflow.Terminar;

public sealed record TrustedWorkflowSuccessorInstruction(
    int RouteId, int ActivityId, int? WorkflowUserId, int FlowId,
    int FlowActivityId, int FlowWorkflowUserId, int RecoveryState,
    int RadicacionActivityState, int DataExtensionId)
{
    public int? WorkflowGroupId { get; init; }
    public bool HasExactlyOneDestination => (WorkflowUserId is > 0) != (WorkflowGroupId is > 0);
}

public interface IWorkflowSuccessorTaskStore
{
    Task<long> InsertStartAsync(TrustedWorkflowSuccessorInstruction instruction, WorkflowTransitionScope scope, CancellationToken cancellationToken);
    Task<int> InsertActiveStateAsync(long successorTaskId, TrustedWorkflowSuccessorInstruction instruction, WorkflowTransitionScope scope, CancellationToken cancellationToken);
}

public interface IWorkflowSuccessorTaskRepository
{
    Task<long> CreateAsync(TrustedWorkflowSuccessorInstruction instruction, WorkflowTransitionScope scope, CancellationToken cancellationToken);
}

public sealed class WorkflowSuccessorTaskRepository(IWorkflowSuccessorTaskStore store) : IWorkflowSuccessorTaskRepository
{
    public async Task<long> CreateAsync(TrustedWorkflowSuccessorInstruction instruction, WorkflowTransitionScope scope, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(instruction);
        ArgumentNullException.ThrowIfNull(scope);
        if (instruction.RouteId <= 0 || instruction.ActivityId <= 0 || !instruction.HasExactlyOneDestination
            || instruction.FlowId < 0 || instruction.FlowActivityId < 0
            || instruction.FlowWorkflowUserId < 0 || instruction.DataExtensionId < 0)
            throw new ArgumentOutOfRangeException(nameof(instruction));

        var successorTaskId = await store.InsertStartAsync(instruction, scope, cancellationToken).ConfigureAwait(false);
        if (successorTaskId <= 0)
            throw new InvalidOperationException("The workflow successor must have a persistent task identifier.");
        var affectedRows = await store.InsertActiveStateAsync(successorTaskId, instruction, scope, cancellationToken).ConfigureAwait(false);
        if (affectedRows != 1)
            throw new InvalidOperationException("The workflow successor must create exactly one active state.");
        return successorTaskId;
    }
}
