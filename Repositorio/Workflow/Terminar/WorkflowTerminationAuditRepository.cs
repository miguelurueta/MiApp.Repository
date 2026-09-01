using Dapper;

namespace MiApp.Repository.Repositorio.Workflow.Terminar;

/// <summary>
/// Audit facts produced by the server after a Normal workflow transition. This
/// type has no request-bound text fields, so a caller cannot inject audit SQL
/// fragments or impersonate an audit operation.
/// </summary>
public sealed record TrustedWorkflowTerminationAudit(
    long WorkflowUserId,
    long WorkflowTaskId,
    long ClosedStateId,
    long SuccessorTaskId,
    bool RadicacionUpdated);

public interface IWorkflowTerminationAuditStore
{
    Task<long> InsertAsync(
        TrustedWorkflowTerminationAudit audit,
        WorkflowTransitionScope scope,
        CancellationToken cancellationToken);
}

public interface IWorkflowTerminationAuditRepository
{
    Task<long> CreateAsync(
        TrustedWorkflowTerminationAudit audit,
        WorkflowTransitionScope scope,
        CancellationToken cancellationToken);
}

/// <summary>
/// Persists the workflow audit before the caller-owned unit of work commits.
/// It owns neither a connection nor a transaction, so any caller failure
/// reverts the audit together with every other transition mutation.
/// </summary>
public sealed class WorkflowTerminationAuditRepository : IWorkflowTerminationAuditRepository
{
    private readonly IWorkflowTerminationAuditStore _store;

    public WorkflowTerminationAuditRepository(IWorkflowTerminationAuditStore store)
    {
        _store = store;
    }

    public async Task<long> CreateAsync(
        TrustedWorkflowTerminationAudit audit,
        WorkflowTransitionScope scope,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(audit);
        ArgumentNullException.ThrowIfNull(scope);

        if (audit.WorkflowUserId <= 0
            || audit.WorkflowTaskId <= 0
            || audit.ClosedStateId <= 0
            || audit.SuccessorTaskId <= 0)
        {
            throw new ArgumentOutOfRangeException(nameof(audit));
        }

        var auditLogId = await _store.InsertAsync(audit, scope, cancellationToken)
            .ConfigureAwait(false);
        if (auditLogId <= 0)
        {
            throw new InvalidOperationException("The workflow audit must create exactly one persistent record.");
        }

        return auditLogId;
    }
}

/// <summary>
/// MySQL/Dapper persistence for the existing workflow audit contract. It uses
/// the shared transaction and verifies the insert before returning its ID.
/// </summary>
public sealed class MySqlWorkflowTerminationAuditStore : IWorkflowTerminationAuditStore
{
    private const string Operation = "Termina";
    private const int TerminationOption = 4;
    private const string OptionDescription = "TERMINACION NORMAL";

    public async Task<long> InsertAsync(
        TrustedWorkflowTerminationAudit audit,
        WorkflowTransitionScope scope,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(audit);
        ArgumentNullException.ThrowIfNull(scope);

        var affectedRows = await scope.Connection.ExecuteAsync(new CommandDefinition(
            """
            INSERT INTO wf_log_workflow
            (
                usuario_workflow_idU_suario,
                fecha_hora,
                operacion,
                ID_TAREA_WORKFLOW,
                datos_operacion,
                opcion,
                descripcion_opcion,
                ip_transacion,
                id_operacion
            )
            VALUES
            (
                @WorkflowUserId,
                @CreatedAt,
                @Operation,
                @WorkflowTaskId,
                @Details,
                @Option,
                @OptionDescription,
                '',
                @ClosedStateId
            );
            """,
            new
            {
                audit.WorkflowUserId,
                audit.WorkflowTaskId,
                audit.ClosedStateId,
                CreatedAt = DateTime.UtcNow,
                Operation,
                Details = BuildDetails(audit),
                Option = TerminationOption,
                OptionDescription
            },
            scope.Transaction,
            cancellationToken: cancellationToken)).ConfigureAwait(false);
        if (affectedRows != 1)
        {
            throw new InvalidOperationException("The workflow audit insert must affect exactly one record.");
        }

        return await scope.Connection.QuerySingleAsync<long>(new CommandDefinition(
            "SELECT LAST_INSERT_ID();",
            transaction: scope.Transaction,
            cancellationToken: cancellationToken)).ConfigureAwait(false);
    }

    private static string BuildDetails(TrustedWorkflowTerminationAudit audit) =>
        $"terminacion=normal;estado_cerrado={audit.ClosedStateId};tarea_sucesora={audit.SuccessorTaskId};radicacion_actualizada={(audit.RadicacionUpdated ? 1 : 0)}";
}
