using MiApp.Models.Models.Workflow.Terminar;

namespace MiApp.Repository.Repositorio.Workflow.Terminar;

public sealed record TrustedWorkflowStateInstruction(
    int RouteId, int ActivityId, int? WorkflowUserId, int FlowId,
    int FlowActivityId, int FlowWorkflowUserId, int RecoveryState,
    int RadicacionActivityState, int StatePriority, int DataExtensionId)
{
    public int? WorkflowGroupId { get; init; }
    public WorkflowTransitionOperation Operation { get; init; } = WorkflowTransitionOperation.Normal;
    public bool HasValidDestination => Operation == WorkflowTransitionOperation.Final
        ? WorkflowUserId is null && WorkflowGroupId is null
        : (WorkflowUserId is > 0) != (WorkflowGroupId is > 0);
}

public sealed record TrustedWorkflowSuccessorInstruction(
    int RouteId, int ActivityId, int? WorkflowUserId, int FlowId,
    int FlowActivityId, int FlowWorkflowUserId, int RecoveryState,
    int RadicacionActivityState, int StatePriority, int DataExtensionId)
{
    public int? WorkflowGroupId { get; init; }
    public bool HasExactlyOneDestination => (WorkflowUserId is > 0) != (WorkflowGroupId is > 0);

    public TrustedWorkflowStateInstruction ToStateInstruction() => new(
        RouteId,
        ActivityId,
        WorkflowUserId,
        FlowId,
        FlowActivityId,
        FlowWorkflowUserId,
        RecoveryState,
        RadicacionActivityState,
        StatePriority,
        DataExtensionId)
    {
        WorkflowGroupId = WorkflowGroupId
    };
}

public interface IWorkflowStateStore
{
    Task<long> InsertActiveStateAsync(long workflowTaskId, TrustedWorkflowStateInstruction instruction, WorkflowTransitionScope scope, CancellationToken cancellationToken);
}

public interface IWorkflowSuccessorTaskStore : IWorkflowStateStore
{
    Task<long> InsertActiveStateAsync(long workflowTaskId, TrustedWorkflowSuccessorInstruction instruction, WorkflowTransitionScope scope, CancellationToken cancellationToken);
}

public interface IWorkflowStateRepository
{
    Task<long> CreateStateAsync(long workflowTaskId, TrustedWorkflowStateInstruction instruction, WorkflowTransitionScope scope, CancellationToken cancellationToken);
}

public interface IWorkflowSuccessorTaskRepository : IWorkflowStateRepository
{
    Task<long> CreateAsync(long workflowTaskId, TrustedWorkflowSuccessorInstruction instruction, WorkflowTransitionScope scope, CancellationToken cancellationToken);
}

public sealed class WorkflowSuccessorTaskRepository(IWorkflowSuccessorTaskStore store)
    : IWorkflowSuccessorTaskRepository, IWorkflowStateRepository
{
    public Task<long> CreateAsync(
        long workflowTaskId,
        TrustedWorkflowSuccessorInstruction instruction,
        WorkflowTransitionScope scope,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(instruction);
        return CreateStateAsync(workflowTaskId, instruction.ToStateInstruction(), scope, cancellationToken);
    }

    public async Task<long> CreateStateAsync(
        long workflowTaskId,
        TrustedWorkflowStateInstruction instruction,
        WorkflowTransitionScope scope,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(instruction);
        ArgumentNullException.ThrowIfNull(scope);
        if (workflowTaskId <= 0 || instruction.RouteId <= 0 || instruction.ActivityId <= 0 || !instruction.HasValidDestination
            || instruction.FlowId < 0 || instruction.FlowActivityId < 0
            || instruction.FlowWorkflowUserId < 0 || instruction.StatePriority < 0 || instruction.DataExtensionId < 0)
            throw new ArgumentOutOfRangeException(nameof(instruction));

        var createdStateId = await store.InsertActiveStateAsync(workflowTaskId, instruction, scope, cancellationToken).ConfigureAwait(false);
        if (createdStateId <= 0)
            throw new InvalidOperationException("The workflow transition must create exactly one active state.");
        return createdStateId;
    }
}
