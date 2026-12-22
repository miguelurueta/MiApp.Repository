using System.Text.RegularExpressions;
using MiApp.Models.Models.DocumentProcessing.IntegracionAlmacenamientoContextoSolicitud;
using MiApp.Repository.DataAccess;
using MiApp.Repository.Repositorio.DataAccess;

namespace MiApp.Repository.Repositorio.DocumentProcessing.IntegracionAlmacenamientoContextoSolicitud;

/// <summary>Lee candidatos y fragmentos comunes; el servicio acredita permisos y vigencia antes de usarlos.</summary>
public interface IStorageProcessingTextQueryRepository
{
    /// <summary>Selecciona como máximo un candidato reciente por documento del gabinete acreditado.</summary>
    /// <param name="scope">Ámbito del servidor.</param>
    /// <param name="cabinet">Gabinete canónico autorizado.</param>
    /// <param name="documentId">Documento opcional que restringe la selección.</param>
    /// <param name="limit">Límite de candidatos; permite solicitar uno adicional para detectar exceso.</param>
    /// <param name="cancellationToken">Cancelación de la lectura.</param>
    /// <returns>Candidatos internos, sin certificar por sí solos permiso, disponibilidad ni versión física.</returns>
    Task<IReadOnlyList<StorageProcessingQueryCandidate>> ConsultarCandidatosAsync(StorageProcessingScope scope, string cabinet, long? documentId, int limit, CancellationToken cancellationToken = default);

    /// <summary>Cuenta fragmentos de un archivo y artefacto acreditados para controlar el presupuesto antes de buscar.</summary>
    /// <param name="identity">Identidad documental del servidor.</param>
    /// <param name="intentId">Intención de la versión candidata.</param>
    /// <param name="fileId">Archivo del manifiesto.</param>
    /// <param name="artifactId">Artefacto que el servicio verificó disponible.</param>
    /// <param name="processor">Tipo OCR/Office del dispatch, sin distinguir mayúsculas.</param>
    /// <param name="cancellationToken">Cancelación de la lectura.</param>
    /// <returns>Total de fragmentos vinculados a esa identidad, nunca un total global.</returns>
    Task<long> ContarFragmentosAsync(StorageProcessingIdentity identity, long intentId, long fileId, long artifactId, string processor, CancellationToken cancellationToken = default);

    /// <summary>Lee o busca literalmente fragmentos acotados del archivo y artefacto verificados.</summary>
    /// <param name="identity">Identidad documental del servidor.</param>
    /// <param name="intentId">Intención de versión candidata.</param>
    /// <param name="fileId">Archivo del manifiesto.</param>
    /// <param name="artifactId">Artefacto acreditado por la inspección del servicio.</param>
    /// <param name="processor">Tipo OCR/Office del dispatch, sin distinguir mayúsculas.</param>
    /// <param name="literal">Texto literal opcional; null permite leer todos los fragmentos del presupuesto.</param>
    /// <param name="limit">Máximo de filas a recuperar, sin paginación pública.</param>
    /// <param name="cancellationToken">Cancelación de la lectura.</param>
    /// <returns>Fragmentos internos con referencia exacta; el servicio revalida antes de contar/paginar públicamente.</returns>
    Task<IReadOnlyList<StorageProcessingQueryChunk>> ConsultarFragmentosAsync(StorageProcessingIdentity identity, long intentId, long fileId,
        long artifactId, string processor, string? literal, int limit, CancellationToken cancellationToken = default);
    /// <summary>Lee referencias canónicas sin seleccionar texto ni abrir artefactos.</summary>
    /// <param name="identity">Identidad común previamente autorizada.</param>
    /// <param name="intentId">Intención del conjunto confirmado.</param>
    /// <param name="fileId">Archivo del manifiesto.</param>
    /// <param name="artifactId">Artefacto del procesador reflejado por el núcleo.</param>
    /// <param name="processor">OCR u Office; no es un identificador SQL del cliente.</param>
    /// <param name="limit">Presupuesto de referencias con elemento centinela.</param>
    /// <param name="cancellationToken">Cancelación de lectura.</param>
    /// <returns>Referencias comunes con Text vacío; no certifica vigencia física por sí sola.</returns>
    Task<IReadOnlyList<StorageProcessingQueryChunk>> ConsultarReferenciasFragmentosAsync(StorageProcessingIdentity identity, long intentId, long fileId, long artifactId, string processor, int limit, CancellationToken cancellationToken = default);
}

/// <summary>Usa Dapper parametrizado y tablas OCR/Office existentes, sin índices o motores nuevos.</summary>
/// <param name="store">Store responsable de transacciones y causas de persistencia.</param>
/// <param name="engine">Motor Dapper de lectura compartido por la aplicación.</param>
public sealed class StorageProcessingTextQueryRepository(StorageProcessingStore store, IDapperCrudEngine engine) : IStorageProcessingTextQueryRepository
{
    /// <summary>Lee referencias canónicas sin seleccionar texto ni abrir artefactos.</summary>
    /// <param name="identity">Identidad común previamente autorizada.</param>
    /// <param name="intentId">Intención del conjunto confirmado.</param>
    /// <param name="fileId">Archivo del manifiesto.</param>
    /// <param name="artifactId">Artefacto del procesador reflejado por el núcleo.</param>
    /// <param name="processor">OCR u Office; no es un identificador SQL del cliente.</param>
    /// <param name="limit">Presupuesto de referencias con elemento centinela.</param>
    /// <param name="cancellationToken">Cancelación de lectura.</param>
    /// <returns>Referencias comunes con Text vacío; no certifica vigencia física por sí sola.</returns>
    public Task<IReadOnlyList<StorageProcessingQueryChunk>> ConsultarReferenciasFragmentosAsync(StorageProcessingIdentity identity, long intentId, long fileId, long artifactId, string processor, int limit, CancellationToken cancellationToken = default) =>
        store.Transaction<IReadOnlyList<StorageProcessingQueryChunk>>(identity.Scope, async session =>
        {
            var query = CrearConsultaFragmentos(identity, intentId, fileId, artifactId, processor, null, limit);
            query.RawSelect = query.RawSelect!.Replace("c.chunk_text AS Text", "'' AS Text", StringComparison.Ordinal);
            var result = await engine.GetAllBeginTransAsync<StorageProcessingQueryChunk>(query, session.Connection, session.Transaction, false);
            if (!result.Success) throw new StorageProcessingException("STORAGE_PROCESSING_DATABASE_FAILED", result.Cause);
            var rows = result.Data.ToArray();
            foreach (var row in rows)
                row.ReferenceKey = StorageProcessingCanonicalIdentity.Encode("storage-fragment-v1", row.ReferenceKey,
                    StorageProcessingCanonicalIdentity.Number(row.ArtifactId), StorageProcessingCanonicalIdentity.Number(row.ChunkId), row.Hash).Digest;
            return rows;
        }, cancellationToken);

    private sealed class TotalFragmentos { public long Value { get; init; } }

    /// <summary>Selecciona la última intención de cada documento sin tratar esta selección como una página pública.</summary>
    /// <param name="scope">Base y ámbito acreditados.</param>
    /// <param name="cabinet">Gabinete canónico.</param>
    /// <param name="documentId">Restricción documental opcional.</param>
    /// <param name="limit">Límite entre uno y mil para controlar candidatos.</param>
    /// <param name="cancellationToken">Cancelación de la lectura.</param>
    /// <returns>Candidatos ordenados internamente que aún requieren autorización y vigencia físicas.</returns>
    public Task<IReadOnlyList<StorageProcessingQueryCandidate>> ConsultarCandidatosAsync(StorageProcessingScope scope, string cabinet, long? documentId, int limit, CancellationToken cancellationToken = default)
    {
        if (!Regex.IsMatch(cabinet ?? "", @"\A[A-Za-z0-9_]{1,80}\z") || documentId is <= 0 || limit is < 1 or > 1000)
            throw new StorageProcessingException("STORAGE_PROCESSING_QUERY_INVALID");
        return store.Transaction<IReadOnlyList<StorageProcessingQueryCandidate>>(scope, async session =>
        {
            var filters = new Dictionary<string, object> { ["scope_key"] = scope.ScopeKey, ["cabinet"] = cabinet! };
            if (documentId.HasValue) filters["document_id"] = documentId.Value;
            return await session.Rows<StorageProcessingQueryCandidate>("intent", filters, limit: limit,
                select: "id AS IntentId,scope_key AS ScopeKey,cabinet AS Cabinet,document_id AS DocumentId,manifest_id AS ManifestId,content_version AS ContentVersion,profile_version AS ProfileVersion,extractor_version AS ExtractorVersion,status AS Status,policy_snapshot AS PolicySnapshot,last_error_code AS LastErrorCode",
                condition: "AND NOT EXISTS (SELECT 1 FROM ra_docproc_storage_intent newer WHERE newer.scope_key=ra_docproc_storage_intent.scope_key AND newer.cabinet=ra_docproc_storage_intent.cabinet AND newer.document_id=ra_docproc_storage_intent.document_id AND newer.id>ra_docproc_storage_intent.id)");
        }, cancellationToken);
    }

    /// <summary>Cuenta solo el archivo/artefacto enlazado para aplicar presupuesto antes de una búsqueda literal.</summary>
    /// <param name="identity">Identidad documental acreditada.</param>
    /// <param name="intentId">Intención candidata.</param>
    /// <param name="fileId">Archivo confirmado del manifiesto.</param>
    /// <param name="artifactId">Artefacto verificado por el servicio.</param>
    /// <param name="processor">Tipo OCR/Office del dispatch, sin distinguir mayúsculas.</param>
    /// <param name="cancellationToken">Cancelación de la lectura.</param>
    /// <returns>Total del archivo acreditado; no acredita por sí mismo permiso ni vigencia física.</returns>
    public Task<long> ContarFragmentosAsync(StorageProcessingIdentity identity, long intentId, long fileId, long artifactId, string processor, CancellationToken cancellationToken = default) =>
        store.Transaction(identity.Scope, async session =>
        {
            var query = CrearConsultaFragmentos(identity, intentId, fileId, artifactId, processor, null, 1);
            query.RawSelect = "COUNT(*) AS Value";
            query.OrderByFields = [];
            var result = await engine.GetAllBeginTransAsync<TotalFragmentos>(query, session.Connection, session.Transaction, false);
            if (!result.Success) throw new StorageProcessingException("STORAGE_PROCESSING_DATABASE_FAILED", result.Cause);
            return result.Data.Single().Value;
        }, cancellationToken);

    /// <summary>Busca con LIKE parametrizado y escape literal independiente de backslash; no calcula una página pública.</summary>
    /// <param name="identity">Identidad del documento acreditado.</param>
    /// <param name="intentId">Intención candidata.</param>
    /// <param name="fileId">Archivo del manifiesto.</param>
    /// <param name="artifactId">Artefacto verificado disponible.</param>
    /// <param name="processor">Tipo OCR/Office del dispatch, sin distinguir mayúsculas.</param>
    /// <param name="literal">Texto literal opcional, no expresión SQL.</param>
    /// <param name="limit">Límite interno de fragmentos.</param>
    /// <param name="cancellationToken">Cancelación de la lectura.</param>
    /// <returns>Fragmentos de la identidad y artefacto con referencias canónicas reproducibles.</returns>
    public Task<IReadOnlyList<StorageProcessingQueryChunk>> ConsultarFragmentosAsync(StorageProcessingIdentity identity, long intentId, long fileId,
        long artifactId, string processor, string? literal, int limit, CancellationToken cancellationToken = default) =>
        store.Transaction<IReadOnlyList<StorageProcessingQueryChunk>>(identity.Scope, async session =>
        {
            var query = CrearConsultaFragmentos(identity, intentId, fileId, artifactId, processor, literal, limit);
            var result = await engine.GetAllBeginTransAsync<StorageProcessingQueryChunk>(query, session.Connection, session.Transaction, false);
            if (!result.Success) throw new StorageProcessingException("STORAGE_PROCESSING_DATABASE_FAILED", result.Cause);
            var rows = result.Data.ToArray();
            foreach (var row in rows)
                row.ReferenceKey = StorageProcessingCanonicalIdentity.Encode("storage-fragment-v1", row.ReferenceKey,
                    StorageProcessingCanonicalIdentity.Number(row.ArtifactId), StorageProcessingCanonicalIdentity.Number(row.ChunkId), row.Hash).Digest;
            return rows;
        }, cancellationToken);

    /// <summary>Construye únicamente identificadores fijos y joins de identidad; todos los valores se parametrizan.</summary>
    /// <param name="identity">Identidad acreditada del documento.</param>
    /// <param name="intentId">Intención de extracción.</param>
    /// <param name="fileId">Archivo confirmado del manifiesto.</param>
    /// <param name="artifactId">Artefacto que se permite consultar.</param>
    /// <param name="processor">Selecciona las tablas fijas OCR u Office.</param>
    /// <param name="literal">Contenido literal opcional para LIKE escapado.</param>
    /// <param name="limit">Límite interno acotado.</param>
    /// <returns>Opciones SQL parametrizadas, sin SQL, tabla o alias elegidos por el cliente.</returns>
    private static QueryOptions CrearConsultaFragmentos(StorageProcessingIdentity identity, long intentId, long fileId, long artifactId, string processor, string? literal, int limit)
    {
        if (identity.DocumentId <= 0 || intentId <= 0 || fileId <= 0 || artifactId <= 0 || limit is < 1 or > 10001
            || !Regex.IsMatch(identity.Cabinet, @"\A[A-Za-z0-9_]{1,80}\z"))
            throw new StorageProcessingException("STORAGE_PROCESSING_QUERY_INVALID");
        var canonicalProcessor = processor?.ToUpperInvariant();
        var prefix = canonicalProcessor switch { "OCR" => "ocr", "OFFICE" => "office", _ => throw new StorageProcessingException("STORAGE_PROCESSING_QUERY_INVALID") };
        var query = new QueryOptions
        {
            TableName = "ra_" + prefix + "_text_chunk c", DefaultAlias = identity.Scope.Alias, EnableAudit = false,
            RawSelect = "d.intent_id AS IntentId,f.id AS ManifestFileId,d.docproc_job_id AS DocprocJobId,'" + canonicalProcessor + "' AS Processor,c.artifact_id AS ArtifactId,c.id AS ChunkId,f.logical_file_id AS LogicalFileId,c.chunk_index AS Sequence,c.page_number AS PageNumber,c.chunk_text AS Text,c.chunk_hash AS Hash,d.dispatch_key AS ReferenceKey",
            Joins = [
                "INNER JOIN ra_docproc_storage_dispatch d ON d." + prefix + "_job_id=c." + prefix + "_job_id",
                "INNER JOIN ra_docproc_storage_manifest_file f ON f.id=d.manifest_file_id",
                "INNER JOIN ra_docproc_storage_intent i ON i.id=d.intent_id AND i.manifest_id=f.manifest_id",
                "INNER JOIN ra_docproc_job p ON p.id=d.docproc_job_id AND p.stored_gabinete=i.cabinet AND p.stored_id_documento=i.document_id",
                "INNER JOIN ra_" + prefix + "_artifact a ON a.id=c.artifact_id AND a." + prefix + "_job_id=c." + prefix + "_job_id",
                "INNER JOIN ra_" + prefix + "_job j ON j.id=c." + prefix + "_job_id"
            ],
            Filters = new() { ["i.scope_key"] = identity.Scope.ScopeKey, ["i.cabinet"] = identity.Cabinet,
                ["i.document_id"] = identity.DocumentId, ["i.id"] = intentId, ["f.id"] = fileId, ["a.id"] = artifactId, ["a.artifact_type"] = "plain_text" },
            RawConditions = ["AND j.status IN ('ready','low_quality')"],
            OrderByFields = [new() { Column = "c.chunk_index", Direction = "ASC" }, new() { Column = "c.id", Direction = "ASC" }],
            Limit = limit
        };
        if (literal is not null)
        {
            if (literal.Length is < 3 or > 200) throw new StorageProcessingException("STORAGE_PROCESSING_QUERY_INVALID");
            query.RawConditions.Add("AND c.chunk_text LIKE @storage_literal ESCAPE '!'");
            query.RawParameters["storage_literal"] = "%" + literal.Replace("!", "!!").Replace("%", "!%").Replace("_", "!_") + "%";
        }
        return query;
    }
}
