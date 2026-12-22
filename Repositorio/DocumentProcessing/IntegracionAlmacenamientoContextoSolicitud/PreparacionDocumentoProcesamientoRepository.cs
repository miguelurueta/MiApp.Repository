using MiApp.Models.Models.DocumentProcessing.IntegracionAlmacenamientoContextoSolicitud;

namespace MiApp.Repository.Repositorio.DocumentProcessing.IntegracionAlmacenamientoContextoSolicitud;

/// <summary>Admite preparación de un único documento en el backfill durable existente, sin recorrer archivos.</summary>
public interface IPreparacionDocumentoProcesamientoRepository
{
    /// <summary>Lee una demanda equivalente o una preparación activa del mismo documento, sin admitir otra.</summary>
    /// <param name="identidad">Identidad común ya autorizada.</param>
    /// <param name="generacion">Generación observada de intención y política.</param>
    /// <param name="cancelacion">Cancelación de lectura.</param>
    /// <returns>Demanda de documento equivalente o activa; null si no existe.</returns>
    Task<StorageProcessingBackfill?> ConsultarPreparacionDocumentoAsync(StorageProcessingIdentity identidad, string generacion,
        CancellationToken cancelacion = default);

    /// <summary>Reutiliza una demanda equivalente o registra un rango cerrado de un documento autorizado.</summary>
    /// <param name="identidad">Identidad común acreditada por el consumidor interno.</param>
    /// <param name="generacion">Generación común que distingue una nueva versión o decisión de política.</param>
    /// <param name="usuarioId">Actor Gestión acreditado; no concede permisos por sí mismo.</param>
    /// <param name="requestId">Correlación segura de admisión.</param>
    /// <param name="cancelacion">Cancelación de admisión y commit.</param>
    /// <returns>Operación existente o nueva; null si la política vigente ya no permite preparación.</returns>
    Task<StorageProcessingBackfill?> SolicitarPreparacionDocumentoAsync(StorageProcessingIdentity identidad, string generacion,
        int usuarioId, string requestId, CancellationToken cancelacion = default);
}

/// <summary>Reutiliza ra_docproc_storage_backfill y su worker; nunca crea una cola OCR por solicitud.</summary>
/// <param name="persistencia">Sesión Dapper transaccional del módulo común.</param>
public sealed class PreparacionDocumentoProcesamientoRepository(StorageProcessingStore persistencia) : IPreparacionDocumentoProcesamientoRepository
{
    /// <summary>Consulta el comando exacto y, si falta, una demanda activa del documento sin confundirla con backfill de gabinete.</summary>
    /// <param name="identidad">Documento autorizado.</param>
    /// <param name="generacion">Generación común de la observación actual.</param>
    /// <param name="cancelacion">Cancelación de la transacción de lectura.</param>
    /// <returns>Demanda exacta o activa con identidad canónica coincidente, o null.</returns>
    public Task<StorageProcessingBackfill?> ConsultarPreparacionDocumentoAsync(StorageProcessingIdentity identidad, string generacion,
        CancellationToken cancelacion = default) => persistencia.Transaction<StorageProcessingBackfill?>(identidad.Scope, async sesion =>
    {
        var documento = StorageProcessingCanonicalIdentity.Document(identidad).Digest;
        var clave = StorageProcessingCanonicalIdentity.Encode("storage-document-demand-v1", documento, StorageProcessingCanonicalIdentity.Required(generacion, 120));
        var exacta = (await sesion.Rows<StorageProcessingBackfill>("backfill", new() { ["operation_key"] = clave.Digest }, limit: 2)).SingleOrDefault();
        if (exacta is not null)
        {
            if (exacta.CanonicalRequest != clave.CanonicalBase64 || exacta.Cabinet != identidad.Cabinet || exacta.UpperDocumentId != identidad.DocumentId)
                throw new StorageProcessingException("STORAGE_PROCESSING_BACKFILL_CONFLICT");
            return exacta;
        }
        var activas = await sesion.Rows<StorageProcessingBackfill>("backfill", new() { ["cabinet"] = identidad.Cabinet,
            ["upper_document_id"] = identidad.DocumentId }, limit: 101, descending: true, condition: "AND status IN ('accepted','running','paused')");
        if (activas.Length > 100) throw new StorageProcessingException("STORAGE_PROCESSING_DEMAND_BUDGET");
        var prefijo = Convert.FromBase64String(StorageProcessingCanonicalIdentity.Encode("storage-document-demand-v1", documento).CanonicalBase64);
        return activas.FirstOrDefault(d => CoincidirIdentidadDemanda(d.CanonicalRequest, prefijo));
    }, cancelacion);

    /// <summary>Contrasta el prefijo de campos canónicos con longitud explícita, sin interpretar ni registrar la carga histórica.</summary>
    /// <param name="carga">Representación canónica Base64 persistida por el módulo.</param>
    /// <param name="prefijo">Dominio e identidad documental esperados, ya codificados por el núcleo.</param>
    /// <returns>True solo para demanda del documento; false para otros comandos o representación inválida.</returns>
    private static bool CoincidirIdentidadDemanda(string carga, byte[] prefijo)
    {
        Span<byte> bytes = stackalloc byte[2048];
        return Convert.TryFromBase64String(carga, bytes, out var longitud) && bytes[..longitud].StartsWith(prefijo);
    }

    /// <summary>Comprueba existencia y política, deduplica entre consumidores y fija límites al documento exacto.</summary>
    /// <param name="identidad">Documento y ámbito resueltos en servidor.</param>
    /// <param name="generacion">Referencia opaca de generación, independiente del contexto consumidor.</param>
    /// <param name="usuarioId">Actor positivo que admitió la preparación.</param>
    /// <param name="requestId">Correlación original acotada a 120 caracteres.</param>
    /// <param name="cancelacion">Cancelación de datos y confirmación.</param>
    /// <returns>Backfill de un documento, o null ante política deshabilitada o pausada.</returns>
    public async Task<StorageProcessingBackfill?> SolicitarPreparacionDocumentoAsync(StorageProcessingIdentity identidad,
        string generacion, int usuarioId, string requestId, CancellationToken cancelacion = default)
    {
        if (usuarioId <= 0 || identidad.DocumentId <= 0) throw new StorageProcessingException("STORAGE_PROCESSING_PREPARATION_INVALID");
        StorageProcessingCanonicalIdentity.Required(requestId, 120);
        var clave = StorageProcessingCanonicalIdentity.Encode("storage-document-demand-v1",
            StorageProcessingCanonicalIdentity.Document(identidad).Digest, StorageProcessingCanonicalIdentity.Required(generacion, 120));
        async Task<StorageProcessingBackfill?> AdmitirPreparacionDocumentoAsync() => await persistencia.Transaction<StorageProcessingBackfill?>(identidad.Scope, async sesion =>
        {
            var general = (await sesion.Rows<StorageProcessingPolicy>("policy", new() { ["cabinet"] = "" }, true, 2)).SingleOrDefault();
            var gabinete = (await sesion.Rows<StorageProcessingPolicy>("policy", new() { ["cabinet"] = identidad.Cabinet }, true, 2)).SingleOrDefault();
            var habilitada = gabinete?.Mode == "enabled" || (gabinete?.Mode ?? "inherit") == "inherit" && general?.Mode == "enabled";
            if (!habilitada || general?.Paused == true || gabinete?.Paused == true) return null;
            if (!await sesion.DocumentExists(identidad)) throw new StorageProcessingException("STORAGE_PROCESSING_DOCUMENT_DELETED");
            var existente = (await sesion.Rows<StorageProcessingBackfill>("backfill", new() { ["operation_key"] = clave.Digest }, true, 2)).SingleOrDefault();
            if (existente is not null)
            {
                if (existente.CanonicalRequest != clave.CanonicalBase64 || existente.Cabinet != identidad.Cabinet || existente.UpperDocumentId != identidad.DocumentId)
                    throw new StorageProcessingException("STORAGE_PROCESSING_BACKFILL_CONFLICT");
                return existente;
            }
            var fila = new StorageProcessingBackfill { OperationKey = clave.Digest, CanonicalRequest = clave.CanonicalBase64,
                ScopeKey = identidad.Scope.ScopeKey, Cabinet = identidad.Cabinet, LastDocumentId = identidad.DocumentId - 1,
                UpperDocumentId = identidad.DocumentId, BatchSize = 1, ActorId = usuarioId, RequestId = requestId,
                CreatedAt = await sesion.UtcNowAsync(), Status = "accepted" };
            fila.Id = await sesion.Insert("backfill", fila);
            return fila;
        }, cancelacion);
        try { return await AdmitirPreparacionDocumentoAsync(); }
        catch (Exception causa) when (StorageProcessingStore.IsDuplicate(causa)) { return await AdmitirPreparacionDocumentoAsync(); }
    }
}
