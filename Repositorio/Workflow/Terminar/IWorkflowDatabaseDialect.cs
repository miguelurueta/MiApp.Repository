using System.Data;
using MiApp.Models.Models.Workflow.Terminar;

namespace MiApp.Repository.Repositorio.Workflow.Terminar;

/// <summary>
/// Dialect-specific primitives required by an atomic workflow transition.
/// Controllers and services must not branch on a database provider.
/// </summary>
public interface IWorkflowDatabaseDialect
{
    string EngineName { get; }

    string QuoteIdentifier(string identifier);

    string QuoteQualifiedName(string schema, string objectName);

    string ActiveTaskLockSql { get; }

    string ConditionalUpdateSql { get; }

    string GeneratedIdentitySql { get; }

    string GetConnectionStringName(string alias);

    string WorkflowCrudTable(string objectName);

    string RadicacionAliasLocalCrudTable(string objectName);

    string RadicacionCrudTable(string schema, string objectName);

    WorkflowTopologyGateResult CreateUnverifiedTopology(
        TrustedWorkflowTopologyRequest request,
        string workflowConnectionString,
        string? radicacionConnectionString);

    Task<WorkflowTopologyMetadata> ReadMetadataAsync(
        IDbConnection connection,
        WorkflowAtomicTopology topology,
        CancellationToken cancellationToken);
}
