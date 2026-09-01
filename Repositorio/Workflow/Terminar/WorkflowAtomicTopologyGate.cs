using Dapper;
using Microsoft.Extensions.Configuration;
using MiApp.Models.Models.Workflow.Terminar;
using MySql.Data.MySqlClient;

namespace MiApp.Repository.Repositorio.Workflow.Terminar;

public enum WorkflowTopologyFailure
{
    None = 0,
    UnsupportedEngine = 1,
    AliasUnavailable = 2,
    InvalidConnectionConfiguration = 3,
    DifferentMySqlInstance = 4,
    SchemaContractUnavailable = 5,
    CrossSchemaPrivilegeUnavailable = 6
}

public sealed record TrustedWorkflowTopologyRequest(
    string WorkflowAlias,
    string? RadicacionAlias,
    bool RequiresRadicacionUpdate);

public sealed record WorkflowTopologyGateResult(
    bool IsEligible,
    WorkflowTopologyFailure Failure,
    WorkflowAtomicTopology? Topology)
{
    public static WorkflowTopologyGateResult Reject(WorkflowTopologyFailure failure) =>
        new(false, failure, null);
}

public sealed record WorkflowTopologyMetadata(
    bool WorkflowTablesAreInnoDb,
    bool RadicacionTableIsInnoDb,
    bool HasCrossSchemaWritePrivilege,
    bool IdempotencySchemaContractSatisfied);

public interface IWorkflowTopologyMetadataReader
{
    Task<WorkflowTopologyMetadata> ReadAsync(
        string workflowConnectionString,
        WorkflowAtomicTopology topology,
        CancellationToken cancellationToken);
}

public interface IWorkflowAtomicTopologyGate
{
    Task<WorkflowTopologyGateResult> ResolveAsync(
        TrustedWorkflowTopologyRequest request,
        CancellationToken cancellationToken);
}

/// <summary>
/// Resolves only server-trusted aliases and verifies that AtomicRequired can use
/// one MySQL connection. It never accepts schemas or connection strings from HTTP.
/// </summary>
public sealed class WorkflowAtomicTopologyGate : IWorkflowAtomicTopologyGate
{
    private readonly IConfiguration _configuration;
    private readonly IWorkflowTopologyMetadataReader _metadataReader;

    public WorkflowAtomicTopologyGate(
        IConfiguration configuration,
        IWorkflowTopologyMetadataReader metadataReader)
    {
        _configuration = configuration;
        _metadataReader = metadataReader;
    }

    public async Task<WorkflowTopologyGateResult> ResolveAsync(
        TrustedWorkflowTopologyRequest request,
        CancellationToken cancellationToken)
    {
        if (!string.Equals(_configuration["DbEngine"], "mysql", StringComparison.OrdinalIgnoreCase))
        {
            return WorkflowTopologyGateResult.Reject(WorkflowTopologyFailure.UnsupportedEngine);
        }

        if (string.IsNullOrWhiteSpace(request.WorkflowAlias)
            || (request.RequiresRadicacionUpdate && string.IsNullOrWhiteSpace(request.RadicacionAlias)))
        {
            return WorkflowTopologyGateResult.Reject(WorkflowTopologyFailure.AliasUnavailable);
        }

        var radicacionConnectionString = string.Empty;

        if (!TryGetMySqlConnectionString(request.WorkflowAlias, out var workflowConnectionString)
            || (request.RequiresRadicacionUpdate
                && !TryGetMySqlConnectionString(request.RadicacionAlias!, out radicacionConnectionString)))
        {
            return WorkflowTopologyGateResult.Reject(WorkflowTopologyFailure.AliasUnavailable);
        }

        try
        {
            var workflowBuilder = new MySqlConnectionStringBuilder(workflowConnectionString);
            var workflowEndpoint = ToEndpoint(workflowBuilder);
            var workflowSchema = RequireSchema(workflowBuilder);

            MySqlConnectionStringBuilder? radicacionBuilder = null;
            MySqlEndpointIdentity? radicacionEndpoint = null;
            string? radicacionSchema = null;

            if (request.RequiresRadicacionUpdate)
            {
                radicacionBuilder = new MySqlConnectionStringBuilder(radicacionConnectionString);
                radicacionEndpoint = ToEndpoint(radicacionBuilder);
                radicacionSchema = RequireSchema(radicacionBuilder);

                if (!workflowEndpoint.IsSameInstance(radicacionEndpoint))
                {
                    return WorkflowTopologyGateResult.Reject(WorkflowTopologyFailure.DifferentMySqlInstance);
                }
            }

            var unverifiedTopology = new WorkflowAtomicTopology(
                request.WorkflowAlias,
                workflowSchema,
                workflowEndpoint,
                request.RadicacionAlias,
                radicacionSchema,
                radicacionEndpoint,
                request.RequiresRadicacionUpdate,
                WorkflowTableIsInnoDb: false,
                RadicacionTableIsInnoDb: false,
                HasCrossSchemaWritePrivilege: false,
                IdempotencySchemaContractSatisfied: false);

            var metadata = await _metadataReader.ReadAsync(
                workflowConnectionString,
                unverifiedTopology,
                cancellationToken);

            var topology = unverifiedTopology with
            {
                WorkflowTableIsInnoDb = metadata.WorkflowTablesAreInnoDb,
                RadicacionTableIsInnoDb = metadata.RadicacionTableIsInnoDb,
                HasCrossSchemaWritePrivilege = metadata.HasCrossSchemaWritePrivilege,
                IdempotencySchemaContractSatisfied = metadata.IdempotencySchemaContractSatisfied
            };

            if (!topology.IdempotencySchemaContractSatisfied
                || !topology.WorkflowTableIsInnoDb
                || (topology.RequiresRadicacionUpdate && !topology.RadicacionTableIsInnoDb))
            {
                return new WorkflowTopologyGateResult(
                    false,
                    WorkflowTopologyFailure.SchemaContractUnavailable,
                    topology);
            }

            if (!topology.IsSingleConnectionEligible)
            {
                return new WorkflowTopologyGateResult(
                    false,
                    WorkflowTopologyFailure.CrossSchemaPrivilegeUnavailable,
                    topology);
            }

            return new WorkflowTopologyGateResult(true, WorkflowTopologyFailure.None, topology);
        }
        catch (ArgumentException)
        {
            return WorkflowTopologyGateResult.Reject(WorkflowTopologyFailure.InvalidConnectionConfiguration);
        }
    }

    private bool TryGetMySqlConnectionString(string alias, out string connectionString)
    {
        connectionString = string.Empty;
        var expectedName = $"MySqlConnection_{alias}";

        var setting = _configuration
            .GetSection("ConnectionStrings")
            .GetChildren()
            .SingleOrDefault(child => string.Equals(child.Key, expectedName, StringComparison.OrdinalIgnoreCase));

        if (setting is null || string.IsNullOrWhiteSpace(setting.Value))
        {
            return false;
        }

        connectionString = setting.Value;
        return true;
    }

    private static MySqlEndpointIdentity ToEndpoint(MySqlConnectionStringBuilder builder)
    {
        if (string.IsNullOrWhiteSpace(builder.Server) || builder.Port == 0)
        {
            throw new ArgumentException("A MySQL endpoint is required.");
        }

        return new MySqlEndpointIdentity(builder.Server, builder.Port, "mysql");
    }

    private static string RequireSchema(MySqlConnectionStringBuilder builder)
    {
        if (string.IsNullOrWhiteSpace(builder.Database))
        {
            throw new ArgumentException("A configured schema is required.");
        }

        return builder.Database;
    }
}

/// <summary>
/// Reads only MySQL metadata using the Workflow principal. No business table is mutated.
/// </summary>
public sealed class MySqlWorkflowTopologyMetadataReader : IWorkflowTopologyMetadataReader
{
    private static readonly string[] WorkflowTables =
    [
        "estados_tarea_workflow",
        "inicio_tareas_workflow",
        "wf_log_workflow",
        "workflow_terminaciones_idempotencia"
    ];

    private const string RadicacionTable = "ra_rad_estados_modulo_radicacion";

    private static readonly string[] IdempotencyColumns =
    [
        "id_terminacion_idempotencia",
        "inicio_tareas_workflow_id_tarea",
        "id_usuario_workflow",
        "operacion",
        "client_request_id",
        "payload_hash",
        "estado",
        "id_estado_cerrado",
        "id_tarea_sucesora",
        "id_log_workflow",
        "radicacion_actualizada",
        "codigo_resultado",
        "resultado_canonico",
        "fecha_creacion",
        "fecha_actualizacion",
        "fecha_expiracion"
    ];

    public async Task<WorkflowTopologyMetadata> ReadAsync(
        string workflowConnectionString,
        WorkflowAtomicTopology topology,
        CancellationToken cancellationToken)
    {
        await using var connection = new MySqlConnection(workflowConnectionString);
        await connection.OpenAsync(cancellationToken);

        var tableRows = await connection.QueryAsync<TableEngineRow>(new CommandDefinition(
            """
            SELECT table_schema AS SchemaName, table_name AS TableName, engine AS Engine
            FROM information_schema.tables
            WHERE (table_schema = @WorkflowSchema AND table_name IN @WorkflowTables)
               OR (@RequiresRadicacionUpdate = 1
                   AND table_schema = @RadicacionSchema
                   AND table_name = @RadicacionTable);
            """,
            new
            {
                topology.WorkflowSchema,
                WorkflowTables,
                topology.RequiresRadicacionUpdate,
                topology.RadicacionSchema,
                RadicacionTable
            },
            cancellationToken: cancellationToken));

        var workflowTablesAreInnoDb = WorkflowTables.All(table =>
            tableRows.Any(row => string.Equals(row.SchemaName, topology.WorkflowSchema, StringComparison.OrdinalIgnoreCase)
                && string.Equals(row.TableName, table, StringComparison.OrdinalIgnoreCase)
                && string.Equals(row.Engine, "InnoDB", StringComparison.OrdinalIgnoreCase)));

        var radicacionTableIsInnoDb = !topology.RequiresRadicacionUpdate || tableRows.Any(row =>
            string.Equals(row.SchemaName, topology.RadicacionSchema, StringComparison.OrdinalIgnoreCase)
            && string.Equals(row.TableName, RadicacionTable, StringComparison.OrdinalIgnoreCase)
            && string.Equals(row.Engine, "InnoDB", StringComparison.OrdinalIgnoreCase));

        var idempotencyColumns = await connection.QueryAsync<string>(new CommandDefinition(
            """
            SELECT column_name
            FROM information_schema.columns
            WHERE table_schema = @WorkflowSchema
              AND table_name = 'workflow_terminaciones_idempotencia';
            """,
            new { topology.WorkflowSchema },
            cancellationToken: cancellationToken));

        var idempotencyIndexes = await connection.QueryAsync<IndexColumnRow>(new CommandDefinition(
            """
            SELECT index_name AS IndexName, column_name AS ColumnName,
                   seq_in_index AS Sequence, non_unique AS NonUnique
            FROM information_schema.statistics
            WHERE table_schema = @WorkflowSchema
              AND table_name = 'workflow_terminaciones_idempotencia'
              AND index_name = 'UX_wf_terminacion_idempotencia_intencion';
            """,
            new { topology.WorkflowSchema },
            cancellationToken: cancellationToken));

        var columnsValid = IdempotencyColumns.All(expected =>
            idempotencyColumns.Contains(expected, StringComparer.OrdinalIgnoreCase));
        var indexValid = idempotencyIndexes
            .OrderBy(row => row.Sequence)
            .Select(row => row.ColumnName)
            .SequenceEqual(
                ["inicio_tareas_workflow_id_tarea", "id_usuario_workflow", "operacion", "client_request_id"],
                StringComparer.OrdinalIgnoreCase)
            && idempotencyIndexes.All(row => row.NonUnique == 0);

        var privilegeRows = await connection.QueryAsync<TablePrivilegeRow>(new CommandDefinition(
            """
            SELECT table_schema AS SchemaName, table_name AS TableName, privilege_type AS Privilege
            FROM information_schema.table_privileges
            WHERE grantee = CONCAT(
                "'", REPLACE(SUBSTRING_INDEX(CURRENT_USER(), '@', 1), "'", "''"),
                "'@'",
                REPLACE(SUBSTRING_INDEX(CURRENT_USER(), '@', -1), "'", "''"),
                "'")
              AND ((table_schema = @WorkflowSchema AND table_name IN @WorkflowTables)
                OR (@RequiresRadicacionUpdate = 1
                    AND table_schema = @RadicacionSchema
                    AND table_name = @RadicacionTable));
            """,
            new
            {
                topology.WorkflowSchema,
                WorkflowTables,
                topology.RequiresRadicacionUpdate,
                topology.RadicacionSchema,
                RadicacionTable
            },
            cancellationToken: cancellationToken));

        var hasCrossSchemaWritePrivilege = HasPrivilege(privilegeRows, topology.WorkflowSchema, "estados_tarea_workflow", "UPDATE")
            && HasPrivilege(privilegeRows, topology.WorkflowSchema, "inicio_tareas_workflow", "INSERT")
            && HasPrivilege(privilegeRows, topology.WorkflowSchema, "wf_log_workflow", "INSERT")
            && HasPrivilege(privilegeRows, topology.WorkflowSchema, "workflow_terminaciones_idempotencia", "SELECT")
            && HasPrivilege(privilegeRows, topology.WorkflowSchema, "workflow_terminaciones_idempotencia", "INSERT")
            && HasPrivilege(privilegeRows, topology.WorkflowSchema, "workflow_terminaciones_idempotencia", "UPDATE")
            && (!topology.RequiresRadicacionUpdate
                || HasPrivilege(privilegeRows, topology.RadicacionSchema!, RadicacionTable, "UPDATE"));

        return new WorkflowTopologyMetadata(
            workflowTablesAreInnoDb,
            radicacionTableIsInnoDb,
            hasCrossSchemaWritePrivilege,
            columnsValid && indexValid);
    }

    private static bool HasPrivilege(
        IEnumerable<TablePrivilegeRow> rows,
        string schema,
        string table,
        string privilege) => rows.Any(row =>
            string.Equals(row.SchemaName, schema, StringComparison.OrdinalIgnoreCase)
            && string.Equals(row.TableName, table, StringComparison.OrdinalIgnoreCase)
            && (string.Equals(row.Privilege, privilege, StringComparison.OrdinalIgnoreCase)
                || string.Equals(row.Privilege, "ALL PRIVILEGES", StringComparison.OrdinalIgnoreCase)));

    private sealed record TableEngineRow(string SchemaName, string TableName, string? Engine);
    private sealed record IndexColumnRow(string IndexName, string ColumnName, int Sequence, int NonUnique);
    private sealed record TablePrivilegeRow(string SchemaName, string TableName, string Privilege);
}
