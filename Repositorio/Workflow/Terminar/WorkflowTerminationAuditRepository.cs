namespace MiApp.Repository.Repositorio.Workflow.Terminar;

public sealed record TrustedWorkflowTerminationAudit(long WorkflowUserId, long WorkflowTaskId, long ClosedStateId, long SuccessorTaskId, bool RadicacionUpdated);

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
        if (audit.WorkflowUserId <= 0 || audit.WorkflowTaskId <= 0 || audit.ClosedStateId <= 0 || audit.SuccessorTaskId <= 0)
            throw new ArgumentOutOfRangeException(nameof(audit));
        var auditLogId = await store.InsertAsync(audit, scope, cancellationToken).ConfigureAwait(false);
        if (auditLogId <= 0)
            throw new InvalidOperationException("The workflow audit must create exactly one persistent record.");
        return auditLogId;
    }
}
