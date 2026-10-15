using MiApp.Models.Models.Workflow.Terminar;

namespace MiApp.Repository.Repositorio.Workflow.Terminar;

public enum WorkflowTerminationSource
{
    ManualConnector = 1,
    ManagedDestination = 2
}

public sealed record TrustedWorkflowTerminationAudit(
    long WorkflowUserId,
    long WorkflowTaskId,
    long ClosedStateId,
    long? SuccessorTaskId,
    bool RadicacionUpdated,
    long? CreatedStateId = null,
    WorkflowTransitionOperation Operation = WorkflowTransitionOperation.Normal)
{
    public long? EffectiveCreatedStateId => CreatedStateId ?? SuccessorTaskId;
    public WorkflowTerminationSource Source { get; init; } = WorkflowTerminationSource.ManualConnector;
    public long? ConnectorId { get; init; }
}

public interface IWorkflowTerminationAuditStore
{
    Task<long> InsertAsync(TrustedWorkflowTerminationAudit audit, WorkflowTransitionScope scope, CancellationToken cancellationToken);
}

public interface IWorkflowTerminationAuditRepository
{
    Task<long> CreateAsync(TrustedWorkflowTerminationAudit audit, WorkflowTransitionScope scope, CancellationToken cancellationToken);
}

public sealed class WorkflowTerminationAuditRepository(IWorkflowTerminationAuditStore store) : IWorkflowTerminationAuditRepository
{
    public async Task<long> CreateAsync(TrustedWorkflowTerminationAudit audit, WorkflowTransitionScope scope, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(audit);
        ArgumentNullException.ThrowIfNull(scope);
        if (audit.WorkflowUserId <= 0
            || audit.WorkflowTaskId <= 0
            || audit.ClosedStateId <= 0
            || audit.EffectiveCreatedStateId is not > 0
            || (audit.Operation == WorkflowTransitionOperation.Final && audit.SuccessorTaskId.HasValue))
            throw new ArgumentOutOfRangeException(nameof(audit));
        var auditLogId = await store.InsertAsync(audit, scope, cancellationToken).ConfigureAwait(false);
        if (auditLogId <= 0)
            throw new InvalidOperationException("The workflow audit must create exactly one persistent record.");
        return auditLogId;
    }
}
