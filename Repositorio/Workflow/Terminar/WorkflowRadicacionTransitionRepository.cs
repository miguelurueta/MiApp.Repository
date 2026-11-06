using MiApp.Models.Models.Workflow.Terminar;

namespace MiApp.Repository.Repositorio.Workflow.Terminar;

public enum WorkflowRadicacionUpdateResolution { NotRequired = 0, Updated = 1 }

public sealed record TrustedRadicacionStateTransition(long RadicacionStateId, long WorkflowTaskId, int ExpectedState, int TargetState)
{
    public long ResponseId { get; init; }
    public int WorkflowRouteId { get; init; }
    public bool BindLegacyResponse { get; init; }
    public ContextoConfiableEnvioInicialRadicacion? ContextoInicialManual { get; init; }
}

public interface IWorkflowRadicacionTransitionStore
{
    Task<int> UpdateAsync(WorkflowAtomicTopology topology, TrustedRadicacionStateTransition transition, WorkflowTransitionScope scope, CancellationToken cancellationToken);
}

public interface IWorkflowRadicacionTransitionRepository
{
    Task<WorkflowRadicacionUpdateResolution> UpdateIfRequiredAsync(WorkflowAtomicTopology topology, TrustedRadicacionStateTransition transition, WorkflowTransitionScope scope, CancellationToken cancellationToken);
}

public sealed class WorkflowRadicacionTransitionRepository(IWorkflowRadicacionTransitionStore store) : IWorkflowRadicacionTransitionRepository
{
    public async Task<WorkflowRadicacionUpdateResolution> UpdateIfRequiredAsync(WorkflowAtomicTopology topology, TrustedRadicacionStateTransition transition, WorkflowTransitionScope scope, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(topology);
        ArgumentNullException.ThrowIfNull(scope);
        if (!topology.RequiresRadicacionUpdate) return WorkflowRadicacionUpdateResolution.NotRequired;
        ArgumentNullException.ThrowIfNull(transition);
        if (!topology.IsSingleConnectionEligible || string.IsNullOrWhiteSpace(topology.RadicacionAlias)
            || string.IsNullOrWhiteSpace(topology.RadicacionSchema))
            throw new InvalidOperationException("The Radicacion topology is not eligible for an atomic update.");
        if (transition.RadicacionStateId <= 0 || transition.WorkflowTaskId <= 0)
            throw new ArgumentOutOfRangeException(nameof(transition));
        var affectedRows = await store.UpdateAsync(topology, transition, scope, cancellationToken).ConfigureAwait(false);
        if (affectedRows != 1)
            throw new InvalidOperationException("The Radicacion conditional update must affect exactly one record.");
        return WorkflowRadicacionUpdateResolution.Updated;
    }
}
