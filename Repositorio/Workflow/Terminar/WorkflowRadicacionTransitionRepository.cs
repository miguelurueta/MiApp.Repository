using Dapper;
using MiApp.Models.Models.Workflow.Terminar;

namespace MiApp.Repository.Repositorio.Workflow.Terminar;

public enum WorkflowRadicacionUpdateResolution
{
    NotRequired = 0,
    Updated = 1
}

/// <summary>
/// Server-resolved Radicacion state transition. It is constructed only after
/// resolving the active workflow task and the applicable completion policy;
/// none of its values are bound from an HTTP request.
/// </summary>
public sealed record TrustedRadicacionStateTransition(
    long RadicacionStateId,
    long WorkflowTaskId,
    int ExpectedState,
    int TargetState);

public interface IWorkflowRadicacionTransitionStore
{
    Task<int> UpdateAsync(
        WorkflowAtomicTopology topology,
        TrustedRadicacionStateTransition transition,
        WorkflowTransitionScope scope,
        CancellationToken cancellationToken);
}

public interface IWorkflowRadicacionTransitionRepository
{
    Task<WorkflowRadicacionUpdateResolution> UpdateIfRequiredAsync(
        WorkflowAtomicTopology topology,
        TrustedRadicacionStateTransition transition,
        WorkflowTransitionScope scope,
        CancellationToken cancellationToken);
}

/// <summary>
/// Updates Radicacion only when the trusted topology requires it. The store
/// receives the transaction scope owned by the workflow unit of work and can
/// never create or commit a transaction independently.
/// </summary>
public sealed class WorkflowRadicacionTransitionRepository : IWorkflowRadicacionTransitionRepository
{
    private readonly IWorkflowRadicacionTransitionStore _store;

    public WorkflowRadicacionTransitionRepository(IWorkflowRadicacionTransitionStore store)
    {
        _store = store;
    }

    public async Task<WorkflowRadicacionUpdateResolution> UpdateIfRequiredAsync(
        WorkflowAtomicTopology topology,
        TrustedRadicacionStateTransition transition,
        WorkflowTransitionScope scope,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(topology);
        ArgumentNullException.ThrowIfNull(scope);

        if (!topology.RequiresRadicacionUpdate)
        {
            return WorkflowRadicacionUpdateResolution.NotRequired;
        }

        ArgumentNullException.ThrowIfNull(transition);

        if (!topology.IsSingleConnectionEligible
            || string.IsNullOrWhiteSpace(topology.RadicacionAlias)
            || string.IsNullOrWhiteSpace(topology.RadicacionSchema))
        {
            throw new InvalidOperationException(
                "The Radicacion topology is not eligible for an atomic update.");
        }

        if (transition.RadicacionStateId <= 0
            || transition.WorkflowTaskId <= 0)
        {
            throw new ArgumentOutOfRangeException(nameof(transition));
        }

        var affectedRows = await _store.UpdateAsync(
                topology,
                transition,
                scope,
                cancellationToken)
            .ConfigureAwait(false);

        if (affectedRows != 1)
        {
            throw new InvalidOperationException(
                "The Radicacion conditional update must affect exactly one record.");
        }

        return WorkflowRadicacionUpdateResolution.Updated;
    }
}

/// <summary>
/// MySQL/Dapper store for the fixed Radicacion state-table contract. The schema
/// is quoted only after the topology gate has resolved its server-configured
/// effective schema; request input can neither select nor modify identifiers.
/// </summary>
public sealed class MySqlWorkflowRadicacionTransitionStore : IWorkflowRadicacionTransitionStore
{
    private const string RadicacionStateTable = "ra_rad_estados_modulo_radicacion";

    public Task<int> UpdateAsync(
        WorkflowAtomicTopology topology,
        TrustedRadicacionStateTransition transition,
        WorkflowTransitionScope scope,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(topology);
        ArgumentNullException.ThrowIfNull(transition);
        ArgumentNullException.ThrowIfNull(scope);

        var table = GetTrustedQualifiedRadicacionStateTable(topology);

        return scope.Connection.ExecuteAsync(new CommandDefinition(
            $"""
            UPDATE {table}
            SET estado = @TargetState
            WHERE id_estado_radicado = @RadicacionStateId
              AND id_tarea_workflow = @WorkflowTaskId
              AND estado = @ExpectedState;
            """,
            transition,
            scope.Transaction,
            cancellationToken: cancellationToken));
    }

    private static string GetTrustedQualifiedRadicacionStateTable(WorkflowAtomicTopology topology)
    {
        if (!topology.RequiresRadicacionUpdate
            || string.IsNullOrWhiteSpace(topology.RadicacionSchema))
        {
            throw new InvalidOperationException(
                "A trusted Radicacion schema is required for its conditional update.");
        }

        return $"{QuoteMySqlIdentifier(topology.RadicacionSchema)}.{QuoteMySqlIdentifier(RadicacionStateTable)}";
    }

    private static string QuoteMySqlIdentifier(string identifier)
    {
        if (identifier.Length > 64 || identifier.IndexOf('\0') >= 0)
        {
            throw new InvalidOperationException("The trusted MySQL identifier is invalid.");
        }

        return $"`{identifier.Replace("`", "``", StringComparison.Ordinal)}`";
    }
}
