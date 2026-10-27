using System.Data;
using System.Text.Json.Serialization;
using System.Text.RegularExpressions;
using MiApp.DTOs.DTOs.Errors;
using MiApp.Models.Models.GestionCorrespondencia.AgentContext.Comun;
using MiApp.Models.Models.GestionCorrespondencia.AgentContext.ContextoHistorico;
using MiApp.Repository.DataAccess;
using MiApp.Repository.Repositorio.DataAccess;

namespace MiApp.Repository.Repositorio.GestionCorrespondencia.GestionRespuesta.AgentContext.Comun;

public sealed class AgentContextReadDiagnostic : AppError
{
    [JsonIgnore] public Exception? Cause { get; init; }
    [JsonIgnore] public string Operation { get; init; } = "read-context";
}
public interface IAgentContextEvidenceRepository
{
    Task SaveAsync(AgentContextEvidence record, string alias);
    Task<AgentContextEvidence?> GetAsync(string scope, string callId, string alias);
    Task<RespuestaHistoricalDocumentReadModel?> DocumentAsync(long id, string alias);
    Task<bool> CanReadAsync(long daUserId, string cabinet, long documentId, string alias);
}
public sealed class AgentContextEvidenceRepository(IDapperCrudEngine engine, IDbConnectionFactory connections) : IAgentContextEvidenceRepository
{
    private static void EnsureAlias(IDbConnectionFactory factory, string alias)
    {
        if (!factory.GetAvailableAliases().Contains(alias, StringComparer.OrdinalIgnoreCase)) throw new UnauthorizedAccessException();
    }
    private async Task<T[]> Rows<T>(QueryOptions query) where T : class
    {
        EnsureAlias(connections, query.DefaultAlias);
        query.EnableAudit = false;
        var result = await engine.GetAllAsync<T>(query);
        if (!result.Success) throw new AgentContextRepositoryFailure(result.Cause, "read-evidence");
        return result.Data.ToArray();
    }
    public async Task SaveAsync(AgentContextEvidence record, string alias)
    {
        EnsureAlias(connections, alias);
        if (!Guid.TryParseExact(record.context_call_id, "D", out _) || record.scope_key.Length is < 1 or > 120
            || record.expires_at <= record.created_at || record.reference_set_json.Length > 1_000_000
            || AgentContextDigest.Of(record.reference_set_json) != record.payload_digest)
            throw new ArgumentException("CONTEXT_EVIDENCE_INVALID");
        if (engine is not IDapperCrudTransactionalEngine writes) throw new InvalidOperationException("TRANSACTION_ENGINE_REQUIRED");
        using var connection = await connections.GetOpenConnectionAsync(alias);
        using var transaction = connection.BeginTransaction(IsolationLevel.ReadCommitted);
        var diagnostic = new DatabaseOperationDiagnostics();
        try
        {
            var values = typeof(AgentContextEvidence).GetProperties().Where(p => p.Name != "id").ToDictionary(p => p.Name, p => p.GetValue(record)!);
            var result = await writes.InsertLongBeginTransV2Async(new QueryOptions {
                TableName = "ra_context_history_call_evidence", DefaultAlias = alias, IdentityColumn = "id", EnableAudit = false,
                ReglasValidacionCampo = values,
                CampoParameterRegla = values.Keys.Select(n => new CampoParameterRegla { Nombre = n, CampoTipo = new CampoTipo { Tipo = "object" } }).ToList()
            }, connection, transaction, CancellationToken.None);
            if (!result.Success) throw new AgentContextRepositoryFailure(result.Cause, "save-evidence");
            transaction.Commit();
        }
        catch (Exception cause)
        {
            diagnostic.Capture("save-evidence", cause);
            try { transaction.Rollback(); } catch (Exception secondary) { diagnostic.CaptureSecondary("rollback", secondary); }
            throw new DatabaseOperationDiagnosticException(diagnostic);
        }
    }
    public async Task<AgentContextEvidence?> GetAsync(string scope, string callId, string alias) =>
        (await Rows<AgentContextEvidence>(new QueryOptions { TableName = "ra_context_history_call_evidence", DefaultAlias = alias,
            Filters = new() { ["scope_key"] = scope, ["context_call_id"] = callId }, Limit = 1 })).SingleOrDefault();
    public async Task<RespuestaHistoricalDocumentReadModel?> DocumentAsync(long id, string alias) =>
        (await Rows<RespuestaHistoricalDocumentReadModel>(new QueryOptions { TableName = "ra_context_history_document_index", DefaultAlias = alias,
            Columns = ["id AS Id", "id_respuesta_radicado AS IdRespuestaRadicado", "id_documento AS IdDocumento", "gabinete AS Gabinete",
                "stable_source_id AS StableSourceId", "fragments_json AS FragmentsJson", "metadata_json AS MetadataJson", "content_hash AS ContentHash", "extraction_status AS ExtractionStatus"],
            Filters = new() { ["id"] = id }, Limit = 1 })).SingleOrDefault();
    public async Task<bool> CanReadAsync(long daUserId, string cabinet, long documentId, string alias)
    {
        if (daUserId <= 0 || documentId <= 0 || !Regex.IsMatch(cabinet, "\\A[A-Za-z0-9_]{1,80}\\z")) return false;
        // Cabinet names must exist in server route metadata before being used as SQL identifiers.
        var routes = await Rows<CabinetRow>(new QueryOptions { TableName = "system1rut", DefaultAlias = alias, Columns = ["gabinete AS Cabinet"],
            Filters = new() { ["gabinete"] = cabinet, ["tipo_rut"] = 1, ["est_rut"] = 1 }, Limit = 100 });
        if (routes.Length == 0 || routes.Select(r => r.Cabinet).Distinct(StringComparer.Ordinal).Count() != 1) return false;
        var groups = await Rows<GroupRow>(new QueryOptions { TableName = "relacion_usu_grup", DefaultAlias = alias,
            Columns = ["GRUPOS_DA_Clave_Grupo AS GroupId"], Filters = new() { ["USUARIOS_DA_Clave_Usuario"] = daUserId }, Limit = 2 });
        if (groups.Length > 1) return false;
        PermissionRow? permission = null;
        if (groups.FirstOrDefault()?.GroupId is > 0)
        {
            var groupPermissions = await Rows<PermissionRow>(new QueryOptions { TableName = "permisos_grupos_gabinetes", DefaultAlias = alias,
                Columns = ["CONSULTA_IMAGEN AS Allowed"], Filters = new() { ["GRUPOS_DA_Clave_Grupo"] = groups[0].GroupId, ["NOMBRE_GABINETE"] = cabinet }, Limit = 2 });
            if (groupPermissions.Length > 1) return false;
            permission = groupPermissions.SingleOrDefault();
        }
        if (permission is null)
        {
            var userPermissions = await Rows<PermissionRow>(new QueryOptions { TableName = "permisos_usuarios_gabinetes", DefaultAlias = alias,
                Columns = ["CONSULTA_IMAGEN AS Allowed"], Filters = new() { ["USUARIOS_DA_Clave_Usuario"] = daUserId, ["NOMBRE_GABINETE"] = cabinet }, Limit = 2 });
            if (userPermissions.Length > 1) return false;
            permission = userPermissions.SingleOrDefault();
        }
        if (permission?.Allowed != 1) return false;
        return (await Rows<IdRow>(new QueryOptions { TableName = routes[0].Cabinet, DefaultAlias = alias, Columns = ["ID AS Id"],
            Filters = new() { ["ID"] = documentId }, Limit = 1 })).Length == 1;
    }
    private sealed class CabinetRow { public string Cabinet { get; set; } = ""; }
    private sealed class GroupRow { public int GroupId { get; set; } }
    private sealed class PermissionRow { public int Allowed { get; set; } }
    private sealed class IdRow { public long Id { get; set; } }
}
public sealed class AgentContextRepositoryFailure(Exception? cause, string operation) : Exception("CONTEXT_REPOSITORY_FAILED", cause)
{
    public string Operation { get; } = operation;
}
