namespace MiApp.Repository.Repositorio.Workflow.Terminar;

public sealed record TrustedWorkflowSuccessorInstruction(
    int RouteId, int ActivityId, int? WorkflowUserId, int FlowId,
    int FlowActivityId, int FlowWorkflowUserId, int RecoveryState,
    int RadicacionActivityState, int StatePriority, int DataExtensionId)
{
    public int? WorkflowGroupId { get; init; }
    public bool HasExactlyOneDestination => (WorkflowUserId is > 0) != (WorkflowGroupId is > 0);
}

public interface IWorkflowSuccessorTaskStore
{
    Task<long> InsertActiveStateAsync(long workflowTaskId, TrustedWorkflowSuccessorInstruction instruction, WorkflowTransitionScope scope, CancellationToken cancellationToken);
}

public interface IWorkflowSuccessorTaskRepository
{
    Task<long> CreateAsync(long workflowTaskId, TrustedWorkflowSuccessorInstruction instruction, WorkflowTransitionScope scope, CancellationToken cancellationToken);
}

public sealed class WorkflowSuccessorTaskRepository(IWorkflowSuccessorTaskStore store) : IWorkflowSuccessorTaskRepository
{
    public async Task<long> CreateAsync(long workflowTaskId, TrustedWorkflowSuccessorInstruction instruction, WorkflowTransitionScope scope, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(instruction);
        ArgumentNullException.ThrowIfNull(scope);
        if (workflowTaskId <= 0 || instruction.RouteId <= 0 || instruction.ActivityId <= 0 || !instruction.HasExactlyOneDestination
            || instruction.FlowId < 0 || instruction.FlowActivityId < 0
            || instruction.FlowWorkflowUserId < 0 || instruction.StatePriority < 0 || instruction.DataExtensionId < 0)
            throw new ArgumentOutOfRangeException(nameof(instruction));

        var successorStateId = await store.InsertActiveStateAsync(workflowTaskId, instruction, scope, cancellationToken).ConfigureAwait(false);
        if (successorStateId <= 0)
            throw new InvalidOperationException("The workflow successor must create exactly one active state.");
        return successorStateId;
    }
}
