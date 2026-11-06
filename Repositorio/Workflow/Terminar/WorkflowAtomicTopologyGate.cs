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
    DifferentTransactionDomain = 4,
    DifferentMySqlInstance = DifferentTransactionDomain,
    SchemaContractUnavailable = 5,
    CrossSchemaPrivilegeUnavailable = 6
}

/// <summary>Solicitud interna del servidor para comprobar si el plan Workflow/DA cabe en una transacción.</summary>
/// <param name="WorkflowAlias">Alias Workflow autorizado.</param>
/// <param name="RadicacionAlias">Alias DA autorizado únicamente cuando aplica una actualización.</param>
/// <param name="RequiresRadicacionUpdate">Indica si el plan debe modificar DA junto con Workflow.</param>
public sealed record TrustedWorkflowTopologyRequest(
    string WorkflowAlias,
    string? RadicacionAlias,
    bool RequiresRadicacionUpdate)
{
    public bool RequiresManualRadicacionContext { get; init; }
}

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
/// one provider-selected connection. It never accepts schemas or connection strings from HTTP.
/// </summary>
public sealed class WorkflowAtomicTopologyGate : IWorkflowAtomicTopologyGate
{
    private readonly IConfiguration _configuration;
    private readonly IWorkflowTopologyMetadataReader _metadataReader;
    private readonly IWorkflowDatabaseDialect _dialect;

    public WorkflowAtomicTopologyGate(
        IConfiguration configuration,
        IWorkflowTopologyMetadataReader metadataReader,
        IWorkflowDatabaseDialect dialect)
    {
        _configuration = configuration;
        _metadataReader = metadataReader;
        _dialect = dialect;
    }

    /// <summary>Comprueba dominio transaccional y metadatos antes de permitir escrituras; amplía las tablas exigidas solo para el contexto manual inicial.</summary>
    /// <param name="request">Alias y necesidades internas acreditados en la preparación del servidor.</param>
    /// <param name="cancellationToken">Cancelación de la comprobación de topología.</param>
    /// <returns>Topología elegible de una conexión o motivo de rechazo sin escribir datos de negocio.</returns>
    public async Task<WorkflowTopologyGateResult> ResolveAsync(
        TrustedWorkflowTopologyRequest request,
        CancellationToken cancellationToken)
    {
        if (!string.Equals(_configuration["DbEngine"]?.Trim(), _dialect.EngineName, StringComparison.OrdinalIgnoreCase))
            return WorkflowTopologyGateResult.Reject(WorkflowTopologyFailure.UnsupportedEngine);

        if (string.IsNullOrWhiteSpace(request.WorkflowAlias)
            || (request.RequiresRadicacionUpdate && string.IsNullOrWhiteSpace(request.RadicacionAlias)))
        {
            return WorkflowTopologyGateResult.Reject(WorkflowTopologyFailure.AliasUnavailable);
        }

        if (!TryGetConnectionString(request.WorkflowAlias, out var workflowConnectionString)
            || (request.RequiresRadicacionUpdate
                && !TryGetConnectionString(request.RadicacionAlias!, out _)))
        {
            return WorkflowTopologyGateResult.Reject(WorkflowTopologyFailure.AliasUnavailable);
        }

        try
        {
            string? radicacionConnectionString = null;
            if (request.RequiresRadicacionUpdate)
                TryGetConnectionString(request.RadicacionAlias!, out radicacionConnectionString);
            var resolution = _dialect.CreateUnverifiedTopology(
                request, workflowConnectionString, radicacionConnectionString);
            if (!resolution.IsEligible || resolution.Topology is null) return resolution;
            var unverifiedTopology = resolution.Topology with
            { RequiresManualRadicacionContext = request.RequiresManualRadicacionContext };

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

    private bool TryGetConnectionString(string alias, out string connectionString)
    {
        connectionString = string.Empty;
        var expectedName = _dialect.GetConnectionStringName(alias);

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

    /// <summary>Consulta motores, contrato de idempotencia y permisos; exige contexto DA transaccional cuando el plan manual lo necesita.</summary>
    /// <param name="workflowConnectionString">Conexión resuelta internamente; no se publica ni registra.</param>
    /// <param name="topology">Esquemas y necesidades de la transacción autorizada.</param>
    /// <param name="cancellationToken">Cancelación de lectura de metadatos.</param>
    /// <returns>Comprobaciones reales de tablas, contrato y permisos del servidor MySQL.</returns>
    public async Task<WorkflowTopologyMetadata> ReadAsync(
        string workflowConnectionString,
        WorkflowAtomicTopology topology,
        CancellationToken cancellationToken)
    {
        await using var connection = new MySqlConnection(workflowConnectionString);
        await connection.OpenAsync(cancellationToken);

        var radicacionTables = topology.RequiresManualRadicacionContext
            ? new[] { RadicacionTable, "tipo_doc_entrante", "system_plantilla_radicado", "remit_dest_interno", "usuario_radicador", "permisos_plantilla" }
            : new[] { RadicacionTable };

        var tableRows = await connection.QueryAsync<TableEngineRow>(new CommandDefinition(
            """
            SELECT table_schema AS SchemaName, table_name AS TableName, engine AS Engine
            FROM information_schema.tables
            WHERE (table_schema = @WorkflowSchema AND table_name IN @WorkflowTables)
               OR (@RequiresRadicacionUpdate = 1
                   AND table_schema = @RadicacionSchema
                   AND table_name IN @RadicacionTables);
            """,
            new
            {
                topology.WorkflowSchema,
                WorkflowTables,
                topology.RequiresRadicacionUpdate,
                topology.RadicacionSchema,
                RadicacionTables = radicacionTables
            },
            cancellationToken: cancellationToken));

        var workflowTablesAreInnoDb = WorkflowTables.All(table =>
            tableRows.Any(row => string.Equals(row.SchemaName, topology.WorkflowSchema, StringComparison.OrdinalIgnoreCase)
                && string.Equals(row.TableName, table, StringComparison.OrdinalIgnoreCase)
                && string.Equals(row.Engine, "InnoDB", StringComparison.OrdinalIgnoreCase)));

        var radicacionTableIsInnoDb = !topology.RequiresRadicacionUpdate || radicacionTables.All(table => tableRows.Any(row =>
            string.Equals(row.SchemaName, topology.RadicacionSchema, StringComparison.OrdinalIgnoreCase)
            && string.Equals(row.TableName, table, StringComparison.OrdinalIgnoreCase)
            && string.Equals(row.Engine, "InnoDB", StringComparison.OrdinalIgnoreCase)));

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
                    AND table_name = @RadicacionTable))
            UNION ALL
            SELECT table_schema AS SchemaName, '*' AS TableName, privilege_type AS Privilege
            FROM information_schema.schema_privileges
            WHERE grantee = CONCAT(
                "'", REPLACE(SUBSTRING_INDEX(CURRENT_USER(), '@', 1), "'", "''"),
                "'@'",
                REPLACE(SUBSTRING_INDEX(CURRENT_USER(), '@', -1), "'", "''"),
                "'")
              AND (table_schema = @WorkflowSchema
                OR (@RequiresRadicacionUpdate = 1 AND table_schema = @RadicacionSchema))
            UNION ALL
            SELECT '*' AS SchemaName, '*' AS TableName, privilege_type AS Privilege
            FROM information_schema.user_privileges
            WHERE grantee = CONCAT(
                "'", REPLACE(SUBSTRING_INDEX(CURRENT_USER(), '@', 1), "'", "''"),
                "'@'",
                REPLACE(SUBSTRING_INDEX(CURRENT_USER(), '@', -1), "'", "''"),
                "'");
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
            && HasPrivilege(privilegeRows, topology.WorkflowSchema, "estados_tarea_workflow", "INSERT")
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
            (string.Equals(row.SchemaName, schema, StringComparison.OrdinalIgnoreCase) || row.SchemaName == "*")
            && (string.Equals(row.TableName, table, StringComparison.OrdinalIgnoreCase) || row.TableName == "*")
            && (string.Equals(row.Privilege, privilege, StringComparison.OrdinalIgnoreCase)
                || string.Equals(row.Privilege, "ALL PRIVILEGES", StringComparison.OrdinalIgnoreCase)));

    private sealed class TableEngineRow
    {
        public string SchemaName { get; set; } = string.Empty;
        public string TableName { get; set; } = string.Empty;
        public string? Engine { get; set; }
    }

    private sealed class IndexColumnRow
    {
        public string IndexName { get; set; } = string.Empty;
        public string ColumnName { get; set; } = string.Empty;
        public long Sequence { get; set; }
        public long NonUnique { get; set; }
    }

    private sealed class TablePrivilegeRow
    {
        public string SchemaName { get; set; } = string.Empty;
        public string TableName { get; set; } = string.Empty;
        public string Privilege { get; set; } = string.Empty;
    }
}
