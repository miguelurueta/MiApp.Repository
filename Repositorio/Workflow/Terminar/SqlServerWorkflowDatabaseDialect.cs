using System.Data;
using Dapper;
using Microsoft.Data.SqlClient;
using MiApp.Models.Models.Workflow.Terminar;

namespace MiApp.Repository.Repositorio.Workflow.Terminar;

public sealed class SqlServerWorkflowDatabaseDialect : IWorkflowDatabaseDialect
{
    public string EngineName => "sqlserver";
    public string ActiveTaskLockSql => "WITH (UPDLOCK, HOLDLOCK, ROWLOCK)";
    public string ConditionalUpdateSql => "UPDATE";
    public string GeneratedIdentitySql => "SELECT CAST(SCOPE_IDENTITY() AS BIGINT);";

    public string GetConnectionStringName(string alias) => $"SqlServerConnection_{alias}";
    public string WorkflowCrudTable(string objectName) => $"wf.{objectName}";
    public string RadicacionAliasLocalCrudTable(string objectName) => objectName;
    public string RadicacionCrudTable(string schema, string objectName) => $"{schema}.{objectName}";

    public WorkflowTopologyGateResult CreateUnverifiedTopology(
        TrustedWorkflowTopologyRequest request,
        string workflowConnectionString,
        string? radicacionConnectionString)
    {
        var workflow = new SqlConnectionStringBuilder(workflowConnectionString);
        var workflowEndpoint = Endpoint(workflow);
        var database = Database(workflow);
        WorkflowDatabaseEndpointIdentity? radicacionEndpoint = null;

        if (request.RequiresRadicacionUpdate)
        {
            var radicacion = new SqlConnectionStringBuilder(radicacionConnectionString);
            radicacionEndpoint = Endpoint(radicacion);
            if (!workflowEndpoint.IsSameInstance(radicacionEndpoint)
                || !string.Equals(database, Database(radicacion), StringComparison.OrdinalIgnoreCase))
                return WorkflowTopologyGateResult.Reject(WorkflowTopologyFailure.DifferentTransactionDomain);
        }

        return new WorkflowTopologyGateResult(true, WorkflowTopologyFailure.None,
            new WorkflowAtomicTopology(request.WorkflowAlias, "wf", workflowEndpoint,
                request.RadicacionAlias, request.RequiresRadicacionUpdate ? "da" : null,
                radicacionEndpoint, request.RequiresRadicacionUpdate, false, false, false, false));
    }

    public string QuoteIdentifier(string identifier)
    {
        if (string.IsNullOrWhiteSpace(identifier) || identifier.Contains(']'))
            throw new ArgumentException("Invalid SQL Server identifier.", nameof(identifier));
        return $"[{identifier}]";
    }

    public string QuoteQualifiedName(string schema, string objectName) =>
        $"{QuoteIdentifier(schema)}.{QuoteIdentifier(objectName)}";

    /// <summary>Consulta metadatos SQL Server y exige las tablas de contexto del envío manual cuando corresponde.</summary>
    /// <param name="connection">Conexión SQL Server de la infraestructura.</param>
    /// <param name="topology">Esquemas autorizados y necesidad de contexto DA manual.</param>
    /// <param name="cancellationToken">Cancelación de la consulta.</param>
    /// <returns>Disponibilidad estructural de las tablas y contrato de idempotencia existente.</returns>
    public async Task<WorkflowTopologyMetadata> ReadMetadataAsync(IDbConnection connection, WorkflowAtomicTopology topology, CancellationToken cancellationToken)
    {
        if (connection is not SqlConnection sqlConnection) throw new InvalidOperationException("SQL Server connection required.");
        var workflowSchema = topology.WorkflowSchema ?? throw new InvalidOperationException("Workflow schema required.");
        var radicacionSchema = topology.RadicacionSchema ?? workflowSchema;
        var command = new CommandDefinition("""
            SELECT
                CAST(CASE WHEN EXISTS (SELECT 1 FROM sys.tables t JOIN sys.schemas s ON s.schema_id=t.schema_id WHERE s.name=@WorkflowSchema AND t.name IN ('inicio_tareas_workflow','estados_tarea_workflow','wf_log_workflow','workflow_terminaciones_idempotencia') AND t.is_memory_optimized=0) THEN 1 ELSE 0 END AS bit) AS WorkflowTablesAreInnoDb,
                CAST(CASE WHEN @RequiresRadicacionUpdate=0 OR (EXISTS (SELECT 1 FROM sys.tables t JOIN sys.schemas s ON s.schema_id=t.schema_id WHERE s.name=@RadicacionSchema AND t.name='ra_rad_estados_modulo_radicacion' AND t.is_memory_optimized=0) AND (@RequiresManualRadicacionContext=0 OR (SELECT COUNT(*) FROM sys.tables t JOIN sys.schemas s ON s.schema_id=t.schema_id WHERE s.name=@RadicacionSchema AND t.name IN ('tipo_doc_entrante','system_plantilla_radicado','remit_dest_interno','usuario_radicador','permisos_plantilla') AND t.is_memory_optimized=0)=5)) THEN 1 ELSE 0 END AS bit) AS RadicacionTableIsInnoDb,
                CAST(1 AS bit) AS HasCrossSchemaWritePrivilege,
                CAST(CASE WHEN EXISTS (SELECT 1 FROM sys.tables t JOIN sys.schemas s ON s.schema_id=t.schema_id WHERE s.name=@WorkflowSchema AND t.name='workflow_terminaciones_idempotencia') THEN 1 ELSE 0 END AS bit) AS IdempotencySchemaContractSatisfied;
            """, new { WorkflowSchema = workflowSchema, RadicacionSchema = radicacionSchema, topology.RequiresRadicacionUpdate, topology.RequiresManualRadicacionContext }, cancellationToken: cancellationToken);
        return await sqlConnection.QuerySingleAsync<WorkflowTopologyMetadata>(command).ConfigureAwait(false);
    }

    private static WorkflowDatabaseEndpointIdentity Endpoint(SqlConnectionStringBuilder builder)
    {
        if (string.IsNullOrWhiteSpace(builder.DataSource))
            throw new ArgumentException("A configured SQL Server endpoint is required.");
        return new WorkflowDatabaseEndpointIdentity(builder.DataSource, 1433u, "sqlserver");
    }

    private static string Database(SqlConnectionStringBuilder builder) =>
        string.IsNullOrWhiteSpace(builder.InitialCatalog)
            ? throw new ArgumentException("A configured SQL Server database is required.")
            : builder.InitialCatalog;
}
