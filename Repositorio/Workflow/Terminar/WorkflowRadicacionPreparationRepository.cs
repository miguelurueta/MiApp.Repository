using MiApp.Models.Models.Workflow.Terminar;
using MiApp.Repository.DataAccess;

namespace MiApp.Repository.Repositorio.Workflow.Terminar;

public sealed class WorkflowRadicacionPreparationRow
{
    public WorkflowRadicacionPreparationRow()
    {
    }

    public WorkflowRadicacionPreparationRow(long radicacionStateId, long workflowTaskId, int currentState)
    {
        RadicacionStateId = radicacionStateId;
        WorkflowTaskId = workflowTaskId;
        CurrentState = currentState;
    }

    public long RadicacionStateId { get; set; }

    public long WorkflowTaskId { get; set; }

    public int CurrentState { get; set; }
}

public enum WorkflowRadicacionPreparationStatus
{
    NotRequired = 0,
    Ready = 1,
    Missing = 2,
    Ambiguous = 3
}

public sealed record WorkflowRadicacionPreparationResult(
    WorkflowRadicacionPreparationStatus Status,
    TrustedRadicacionStateTransition? Transition);

public interface IWorkflowRadicacionPreparationStore
{
    Task<IReadOnlyList<WorkflowRadicacionPreparationRow>> FindAsync(
        long workflowTaskId,
        int expectedState,
        string radicacionAlias,
        CancellationToken cancellationToken);
}

public interface IWorkflowRadicacionPreparationRepository
{
    Task<WorkflowRadicacionPreparationResult> ResolveAsync(
        bool required,
        long workflowTaskId,
        int expectedState,
        int targetState,
        string? radicacionAlias,
        CancellationToken cancellationToken);
}

public sealed class WorkflowRadicacionPreparationRepository(
    IWorkflowRadicacionPreparationStore store)
    : IWorkflowRadicacionPreparationRepository
{
    public async Task<WorkflowRadicacionPreparationResult> ResolveAsync(
        bool required,
        long workflowTaskId,
        int expectedState,
        int targetState,
        string? radicacionAlias,
        CancellationToken cancellationToken)
    {
        if (!required)
        {
            return new(WorkflowRadicacionPreparationStatus.NotRequired, null);
        }

        if (workflowTaskId <= 0)
        {
            throw new ArgumentOutOfRangeException(nameof(workflowTaskId));
        }

        if (string.IsNullOrWhiteSpace(radicacionAlias))
        {
            return new(WorkflowRadicacionPreparationStatus.Missing, null);
        }

        var matches = await store.FindAsync(
            workflowTaskId,
            expectedState,
            radicacionAlias,
            cancellationToken).ConfigureAwait(false);
        if (matches.Count == 0)
        {
            return new(WorkflowRadicacionPreparationStatus.Missing, null);
        }

        if (matches.Count != 1)
        {
            return new(WorkflowRadicacionPreparationStatus.Ambiguous, null);
        }

        var row = matches[0];
        return new(
            WorkflowRadicacionPreparationStatus.Ready,
            new TrustedRadicacionStateTransition(
                row.RadicacionStateId,
                row.WorkflowTaskId,
                row.CurrentState,
                targetState));
    }
}

public sealed class WorkflowRadicacionPreparationStore(IDapperCrudEngine crud, IWorkflowDatabaseDialect dialect)
    : IWorkflowRadicacionPreparationStore
{
    public async Task<IReadOnlyList<WorkflowRadicacionPreparationRow>> FindAsync(
        long workflowTaskId,
        int expectedState,
        string radicacionAlias,
        CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        var result = await crud.GetAllAsync<WorkflowRadicacionPreparationRow>(new QueryOptions
        {
            DefaultAlias = radicacionAlias,
            TableName = dialect.RadicacionAliasLocalCrudTable("ra_rad_estados_modulo_radicacion"),
            RawSelect = "id_estado_radicado AS RadicacionStateId, id_tarea_workflow AS WorkflowTaskId, estado AS CurrentState",
            Filters = new() { ["id_tarea_workflow"] = workflowTaskId, ["estado"] = expectedState },
            Limit = 2
        }).ConfigureAwait(false);
        cancellationToken.ThrowIfCancellationRequested();
        if (!result.Success) throw WorkflowPersistenceFailure.From(result, WorkflowFailureOperation.ReadRadicacion);
        return result.Data.ToArray();
    }
}
