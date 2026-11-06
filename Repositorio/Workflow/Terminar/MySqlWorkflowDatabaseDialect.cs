using System.Data;
using Dapper;
using MiApp.Models.Models.Workflow.Terminar;
using MySql.Data.MySqlClient;

namespace MiApp.Repository.Repositorio.Workflow.Terminar;

public sealed class MySqlWorkflowDatabaseDialect : IWorkflowDatabaseDialect
{
    private static readonly string[] WorkflowTables =
        ["inicio_tareas_workflow", "estados_tarea_workflow", "wf_log_workflow", "workflow_terminaciones_idempotencia"];

    public string EngineName => "mysql";
    public string ActiveTaskLockSql => "FOR UPDATE";
    public string ConditionalUpdateSql => "UPDATE";
    public string GeneratedIdentitySql => "SELECT LAST_INSERT_ID();";

    public string GetConnectionStringName(string alias) => $"MySqlConnection_{alias}";
    public string WorkflowCrudTable(string objectName) => objectName;
    public string RadicacionAliasLocalCrudTable(string objectName) => objectName;
    public string RadicacionCrudTable(string schema, string objectName) => $"{schema}.{objectName}";

    public WorkflowTopologyGateResult CreateUnverifiedTopology(
        TrustedWorkflowTopologyRequest request,
        string workflowConnectionString,
        string? radicacionConnectionString)
    {
        var workflow = new MySqlConnectionStringBuilder(workflowConnectionString);
        var workflowEndpoint = Endpoint(workflow);
        var workflowSchema = Schema(workflow);
        WorkflowDatabaseEndpointIdentity? radicacionEndpoint = null;
        string? radicacionSchema = null;

        if (request.RequiresRadicacionUpdate)
        {
            var radicacion = new MySqlConnectionStringBuilder(radicacionConnectionString);
            radicacionEndpoint = Endpoint(radicacion);
            radicacionSchema = Schema(radicacion);
            if (!workflowEndpoint.IsSameInstance(radicacionEndpoint))
                return WorkflowTopologyGateResult.Reject(WorkflowTopologyFailure.DifferentTransactionDomain);
        }

        return new WorkflowTopologyGateResult(true, WorkflowTopologyFailure.None,
            new WorkflowAtomicTopology(request.WorkflowAlias, workflowSchema, workflowEndpoint,
                request.RadicacionAlias, radicacionSchema, radicacionEndpoint,
                request.RequiresRadicacionUpdate, false, false, false, false));
    }

    public string QuoteIdentifier(string identifier)
    {
        if (string.IsNullOrWhiteSpace(identifier) || identifier.Contains('`'))
            throw new ArgumentException("Invalid MySQL identifier.", nameof(identifier));
        return $"`{identifier}`";
    }

    public string QuoteQualifiedName(string schema, string objectName) =>
        $"{QuoteIdentifier(schema)}.{QuoteIdentifier(objectName)}";

    /// <summary>Consulta el contrato de la topología MySQL y los motores de las tablas requeridas por el plan.</summary>
    /// <param name="connection">Conexión MySQL abierta por la infraestructura.</param>
    /// <param name="topology">Esquemas y necesidades DA acreditados por el servidor.</param>
    /// <param name="cancellationToken">Cancelación de las consultas de metadatos.</param>
    /// <returns>Estado del contrato de tablas, idempotencia y permisos sin modificar datos de negocio.</returns>
    public async Task<WorkflowTopologyMetadata> ReadMetadataAsync(
        IDbConnection connection, WorkflowAtomicTopology topology, CancellationToken cancellationToken)
    {
        if (connection is not MySqlConnection)
            throw new InvalidOperationException("MySQL connection required.");
        cancellationToken.ThrowIfCancellationRequested();

        var radicacionTables = topology.RequiresManualRadicacionContext
            ? new[] { "ra_rad_estados_modulo_radicacion", "tipo_doc_entrante", "system_plantilla_radicado", "remit_dest_interno", "usuario_radicador", "permisos_plantilla" }
            : new[] { "ra_rad_estados_modulo_radicacion" };

        var tables = (await connection.QueryAsync<TableRow>(new CommandDefinition(
            """
            SELECT table_schema AS SchemaName, table_name AS TableName, engine AS Engine
            FROM information_schema.tables
            WHERE (table_schema=@WorkflowSchema AND table_name IN @WorkflowTables)
               OR (@RequiresRadicacionUpdate=1 AND table_schema=@RadicacionSchema
                   AND table_name IN @RadicacionTables);
            """,
            new { topology.WorkflowSchema, WorkflowTables, topology.RequiresRadicacionUpdate, topology.RadicacionSchema, RadicacionTables = radicacionTables },
            cancellationToken: cancellationToken))).ToArray();
        var workflowReady = WorkflowTables.All(name => tables.Any(row =>
            Same(row.SchemaName, topology.WorkflowSchema) && Same(row.TableName, name) && Same(row.Engine, "InnoDB")));
        var radicacionReady = !topology.RequiresRadicacionUpdate || radicacionTables.All(name => tables.Any(row =>
            Same(row.SchemaName, topology.RadicacionSchema) && Same(row.TableName, name)
            && Same(row.Engine, "InnoDB")));

        var contract = await connection.QuerySingleAsync<ContractRow>(new CommandDefinition(
            """
            SELECT
              (SELECT COUNT(DISTINCT column_name) FROM information_schema.columns
               WHERE table_schema=@WorkflowSchema AND table_name='workflow_terminaciones_idempotencia'
                 AND column_name IN @RequiredColumns) AS ColumnCount,
              (SELECT COUNT(*) FROM information_schema.statistics
               WHERE table_schema=@WorkflowSchema AND table_name='workflow_terminaciones_idempotencia'
                 AND index_name='UX_wf_terminacion_idempotencia_intencion' AND non_unique=0) AS IndexColumnCount;
            """,
            new
            {
                topology.WorkflowSchema,
                RequiredColumns = new[] { "id_terminacion_idempotencia", "inicio_tareas_workflow_id_tarea", "id_usuario_workflow", "operacion", "client_request_id", "payload_hash", "estado", "resultado_canonico" }
            }, cancellationToken: cancellationToken));

        var privilegeCount = await connection.ExecuteScalarAsync<int>(new CommandDefinition(
            """
            SELECT COUNT(*) FROM information_schema.table_privileges
            WHERE grantee=CONCAT("'",SUBSTRING_INDEX(CURRENT_USER(),'@',1),"'@'",SUBSTRING_INDEX(CURRENT_USER(),'@',-1),"'")
              AND ((table_schema=@WorkflowSchema AND table_name IN @WorkflowTables)
                OR (@RequiresRadicacionUpdate=1 AND table_schema=@RadicacionSchema
                    AND table_name='ra_rad_estados_modulo_radicacion'));
            """,
            new { topology.WorkflowSchema, WorkflowTables, topology.RequiresRadicacionUpdate, topology.RadicacionSchema },
            cancellationToken: cancellationToken));

        return new WorkflowTopologyMetadata(
            workflowReady, radicacionReady, privilegeCount > 0,
            contract.ColumnCount == 8 && contract.IndexColumnCount == 4);
    }

    private static bool Same(string? left, string? right) =>
        string.Equals(left, right, StringComparison.OrdinalIgnoreCase);

    private static WorkflowDatabaseEndpointIdentity Endpoint(MySqlConnectionStringBuilder builder)
    {
        if (string.IsNullOrWhiteSpace(builder.Server) || builder.Port == 0)
            throw new ArgumentException("A configured MySQL endpoint is required.");
        return new WorkflowDatabaseEndpointIdentity(builder.Server, builder.Port, "mysql");
    }

    private static string Schema(MySqlConnectionStringBuilder builder) =>
        string.IsNullOrWhiteSpace(builder.Database)
            ? throw new ArgumentException("A configured MySQL database is required.")
            : builder.Database;

    private sealed record TableRow(string SchemaName, string TableName, string? Engine);
    private sealed record ContractRow(int ColumnCount, int IndexColumnCount);
}
