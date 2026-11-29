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
/// <summary>Conserva evidencia histórica y delega su permiso de lectura al contrato común.</summary>
public sealed class AgentContextEvidenceRepository : IAgentContextEvidenceRepository
{
    private readonly IDapperCrudEngine engine;
    private readonly IDbConnectionFactory connections;
    private readonly MiApp.Repository.Repositorio.DocumentProcessing.IntegracionAlmacenamientoContextoSolicitud.IStorageProcessingReadAuthorizationRepository authorization;

    /// <summary>Conserva la firma de construcción histórica de dos argumentos, incluida su compatibilidad binaria.</summary>
    /// <param name="engine">Motor Dapper existente.</param>
    /// <param name="connections">Catálogo de alias del servidor.</param>
    public AgentContextEvidenceRepository(IDapperCrudEngine engine, IDbConnectionFactory connections)
        : this(engine, connections, new MiApp.Repository.Repositorio.DocumentProcessing.IntegracionAlmacenamientoContextoSolicitud.StorageProcessingReadAuthorizationRepository(engine, connections)) { }

    /// <summary>Permite inyectar el lector común al componer el módulo sin modificar los consumidores históricos.</summary>
    /// <param name="engine">Motor Dapper existente.</param>
    /// <param name="connections">Catálogo de alias del servidor.</param>
    /// <param name="readAuthorization">Contrato común de lectura documental vigente.</param>
    public AgentContextEvidenceRepository(IDapperCrudEngine engine, IDbConnectionFactory connections,
        MiApp.Repository.Repositorio.DocumentProcessing.IntegracionAlmacenamientoContextoSolicitud.IStorageProcessingReadAuthorizationRepository readAuthorization)
    {
        this.engine = engine;
        this.connections = connections;
        authorization = readAuthorization;
    }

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
    /// <summary>Conserva la autorización histórica mediante el lector común sin hacer depender el núcleo de AgentContext.</summary>
    /// <param name="daUserId">Actor DocuArchi acreditado.</param>
    /// <param name="cabinet">Gabinete que se contrasta con metadatos del servidor.</param>
    /// <param name="documentId">Documento solicitado dentro del gabinete.</param>
    /// <param name="alias">Alias acreditado del servidor.</param>
    /// <returns>Acceso histórico permitido o denegado; conserva envoltura de fallos de lectura existente.</returns>
    /// <remarks>CanReadAsync conserva el contrato público previo y sus consumidores.</remarks>
    public async Task<bool> CanReadAsync(long daUserId, string cabinet, long documentId, string alias)
    {
        try { return await authorization.PuedeLeerDocumentoAsync(daUserId, cabinet, documentId, alias); }
        catch (MiApp.Models.Models.DocumentProcessing.IntegracionAlmacenamientoContextoSolicitud.StorageProcessingException error)
            when (error.Code == "STORAGE_PROCESSING_AUTHORIZATION_FAILED")
        { throw new AgentContextRepositoryFailure(error.InnerException, "read-evidence"); }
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
