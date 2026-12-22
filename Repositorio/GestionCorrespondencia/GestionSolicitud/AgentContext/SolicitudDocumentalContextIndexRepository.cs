using System.Text.Json;
using MiApp.Models.Models.DocumentProcessing.IntegracionAlmacenamientoContextoSolicitud;
using MiApp.Models.Models.GestionCorrespondencia.GestionSolicitud.AgentContext;
using MiApp.Repository.DataAccess;
using MiApp.Repository.Repositorio.DataAccess;

namespace MiApp.Repository.Repositorio.GestionCorrespondencia.GestionSolicitud.AgentContext;

/// <summary>Persistencia interna de instantaneas autorizadas; no resuelve permisos ni lee originales.</summary>
public interface ISolicitudDocumentalContextIndexRepository
{
    /// <summary>Guarda asociaciones, referencias, auditoria y checkpoint en una sola transaccion.</summary>
    /// <param name="ambito">Ambito acreditado del indexador.</param>
    /// <param name="proyeccion">Inventario autorizado con revision esperada y evento estable.</param>
    /// <param name="cancelacion">Cancelacion del lote.</param>
    /// <returns>Contexto confirmado, o la proyeccion actual si el mismo evento ya se aplico sin diferencias.</returns>
    Task<SolicitudContextoFila> GuardarProyeccionAsync(StorageProcessingScope ambito, SolicitudContextoProyeccion proyeccion, CancellationToken cancelacion = default);

    /// <summary>Consulta una instantanea interna sin convertir sus referencias en texto o permisos.</summary>
    /// <param name="ambito">Ambito acreditado por el consumidor.</param>
    /// <param name="identidadResuelta">Identidad canonica estable del contexto.</param>
    /// <param name="cancelacion">Cancelacion de la lectura.</param>
    /// <returns>Contexto y asociaciones vigentes, o nulo cuando no existe en ese ambito.</returns>
    Task<SolicitudContextoPersistido?> ConsultarContextoAsync(StorageProcessingScope ambito, string identidadResuelta, CancellationToken cancelacion = default);
}

/// <summary>Escritura atomica con revision optimista y claves canonicas compartidas.</summary>
/// <param name="conexiones">Factoria existente de conexiones.</param>
/// <param name="motor">Motor Dapper compartido con capacidades transaccionales.</param>
public sealed class SolicitudDocumentalContextIndexRepository(IDbConnectionFactory conexiones, IDapperCrudEngine motor) : ISolicitudDocumentalContextIndexRepository
{
    private readonly PersistenciaContextoSolicitud _persistencia = new(conexiones, motor);

    /// <summary>Valida el lote antes de abrir conexion y confirma las cinco tablas como una unidad.</summary>
    /// <param name="ambito">Ambito confiable del indexador, comun a todos los documentos.</param>
    /// <param name="proyeccion">Inventario, referencias comunes, revision y evento idempotente.</param>
    /// <param name="cancelacion">Token observado antes de escribir y confirmar.</param>
    /// <returns>Fila confirmada; conflicto o error controlado revierte documentos, auditoria y cursor.</returns>
    public Task<SolicitudContextoFila> GuardarProyeccionAsync(StorageProcessingScope ambito, SolicitudContextoProyeccion proyeccion, CancellationToken cancelacion = default)
    {
        SolicitudContextoReglas.ValidarProyeccion(ambito, proyeccion);
        return _persistencia.EjecutarTransaccionAsync(ambito, sesion => GuardarLoteAsync(sesion, ambito, proyeccion), cancelacion);
    }

    /// <summary>Lee contexto y referencias bajo el mismo bloqueo que utiliza el escritor.</summary>
    /// <param name="ambito">Ambito confiable del consumidor interno.</param>
    /// <param name="identidadResuelta">Identidad canonica resuelta fuera de esta capa.</param>
    /// <param name="cancelacion">Token de cancelacion.</param>
    /// <returns>Instantanea vigente con referencias de ready/partial, o nulo.</returns>
    public Task<SolicitudContextoPersistido?> ConsultarContextoAsync(StorageProcessingScope ambito, string identidadResuelta, CancellationToken cancelacion = default) =>
        _persistencia.EjecutarTransaccionAsync<SolicitudContextoPersistido?>(ambito, async sesion =>
        {
            var clave = SolicitudContextoReglas.ObtenerClaveContexto(ambito, identidadResuelta);
            var contexto = await ConsultarFilaContextoAsync(sesion, clave).ConfigureAwait(false);
            if (contexto is null) return null;
            var documentos = (await sesion.ConsultarFilasAsync<SolicitudDocumentoFila>(new() { ["context_id"] = contexto.Id }).ConfigureAwait(false))
                .Where(d => ConsultarVinculoVigente(d.MetadataJson)).ToArray();
            var fragmentos = new List<SolicitudFragmentoFila>();
            foreach (var documento in documentos.Where(d => d.ExtractionStatus is "ready" or "partial"))
            {
                var referencias = await sesion.ConsultarFilasAsync<SolicitudFragmentoFila>(new() { ["document_context_id"] = documento.Id }).ConfigureAwait(false);
                if (referencias.Any(f => f.ExtractionRef != documento.ExtractionRef))
                    throw new StorageProcessingException("SOLICITUD_CONTEXTO_FRAGMENTO_INVALIDO");
                fragmentos.AddRange(referencias.OrderBy(f => f.SelectionOrder));
            }
            return new SolicitudContextoPersistido { Contexto = contexto, Documentos = documentos, Fragmentos = fragmentos };
        }, cancelacion);

    /// <summary>Aplica una instantanea y detecta reintentos incompatibles antes de modificar el contexto.</summary>
    /// <param name="sesion">Sesion compartida por las cinco tablas.</param>
    /// <param name="ambito">Ambito original para las claves canonicas.</param>
    /// <param name="proyeccion">Lote validado, sin texto ni JSON libre.</param>
    /// <returns>Proyeccion actualizada aun pendiente del commit externo.</returns>
    private static async Task<SolicitudContextoFila> GuardarLoteAsync(PersistenciaContextoSolicitud.Sesion sesion,
        StorageProcessingScope ambito, SolicitudContextoProyeccion proyeccion)
    {
        var clave = SolicitudContextoReglas.ObtenerClaveContexto(ambito, proyeccion.IdentidadResuelta);
        var evento = StorageProcessingCanonicalIdentity.Encode("solicitud-event-v1", ambito.ScopeKey, proyeccion.EventoOrigen, clave.Digest, "projection");
        var firma = StorageProcessingCanonicalIdentity.Encode("solicitud-projection-v1", JsonSerializer.Serialize(proyeccion)).Digest;
        var contexto = await ConsultarFilaContextoAsync(sesion, clave).ConfigureAwait(false);
        var repetido = (await sesion.ConsultarFilasAsync<SolicitudEventoFila>(new() { ["event_key"] = evento.Digest }, 2).ConfigureAwait(false)).SingleOrDefault();
        if (repetido is not null)
        {
            ValidarIdentidadOriginal(repetido.PayloadJson, evento.CanonicalBase64);
            using var carga = JsonDocument.Parse(repetido.PayloadJson!);
            if (contexto is null || carga.RootElement.GetProperty("ProjectionHash").GetString() != firma)
                throw new StorageProcessingException("SOLICITUD_CONTEXTO_EVENTO_CONFLICTO");
            return contexto;
        }
        if ((contexto?.ContextVersion ?? 0) != proyeccion.RevisionEsperada)
            throw new StorageProcessingException("SOLICITUD_CONTEXTO_REVISION_CONFLICTO");
        var ahora = DateTime.UtcNow;
        var anterior = contexto?.ContextVersion ?? 0;
        contexto ??= new SolicitudContextoFila { ScopeKey = sesion.ClaveAmbito, ContextKey = clave.Digest,
            SolicitudIdentity = StorageProcessingCanonicalIdentity.Required(proyeccion.IdentidadResuelta, 500),
            CreatedAt = ahora, MetadataJson = JsonSerializer.Serialize(new { CanonicalIdentity = clave.CanonicalBase64 }) };
        contexto.Radicado = proyeccion.Radicado;
        contexto.IdTareaWf = proyeccion.IdTareaWf;
        contexto.IdSolicitud = proyeccion.IdSolicitud;
        contexto.ContextVersion = checked(anterior + 1);
        contexto.UpdatedAt = ahora;
        contexto.IndexedAt = ahora;
        contexto.SourceHash = firma;
        contexto.InventoryComplete = proyeccion.InventarioCompleto;
        if (contexto.Id == 0) contexto.Id = await sesion.InsertarFilaAsync(contexto).ConfigureAwait(false);
        var existentes = await sesion.ConsultarFilasAsync<SolicitudDocumentoFila>(new() { ["context_id"] = contexto.Id }).ConfigureAwait(false);
        var actuales = new List<SolicitudDocumentoFila>();
        var vistos = new HashSet<string>(StringComparer.Ordinal);
        foreach (var entrada in proyeccion.Documentos.OrderBy(d => StorageProcessingCanonicalIdentity.Document(d.Identidad).Digest, StringComparer.Ordinal))
        {
            var identidad = StorageProcessingCanonicalIdentity.Document(entrada.Identidad);
            vistos.Add(identidad.Digest);
            var fila = existentes.SingleOrDefault(d => d.SourceKey == identidad.Digest);
            actuales.Add(await GuardarAsociacionAsync(sesion, ambito, proyeccion.EventoOrigen, contexto, entrada, fila, ahora).ConfigureAwait(false));
        }
        foreach (var omitido in existentes.Where(d => !vistos.Contains(d.SourceKey) && ConsultarVinculoVigente(d.MetadataJson)))
        {
            if (!proyeccion.InventarioCompleto) { actuales.Add(omitido); continue; }
            var entrada = new SolicitudDocumentoProyeccion { Identidad = new(ambito, omitido.Gabinete, omitido.IdDocumento), Estado = "stale", MotivoDisponibilidad = "unlinked" };
            await GuardarAsociacionAsync(sesion, ambito, proyeccion.EventoOrigen, contexto, entrada, omitido, ahora, false).ConfigureAwait(false);
        }
        if (actuales.Count > 200) throw new StorageProcessingException("SOLICITUD_CONTEXTO_LIMITE_EXCEDIDO");
        ActualizarCobertura(contexto, actuales);
        // La insercion inicial ya reservo la identidad: actualizacion exacta con su revision actual.
        await sesion.ActualizarFilaAsync(contexto, anterior == 0 ? 1 : anterior).ConfigureAwait(false);
        await sesion.InsertarFilaAsync(new SolicitudEventoFila { ScopeKey = sesion.ClaveAmbito, EventKey = evento.Digest,
            ContextId = contexto.Id, EventType = "projection", EventStatus = "processed",
            PayloadJson = JsonSerializer.Serialize(new { CanonicalIdentity = evento.CanonicalBase64, ProjectionHash = firma, Revision = contexto.ContextVersion }),
            CreatedAt = ahora, UpdatedAt = ahora, ProcessedAt = ahora }).ConfigureAwait(false);
        if (proyeccion.Checkpoint is { } checkpoint)
            await SolicitudDocumentalContextEventRepository.AvanzarCheckpointAsync(sesion, ambito, checkpoint, ahora).ConfigureAwait(false);
        if (proyeccion.Seguimiento is { } seguimiento)
            await SeguimientoIndexacionSolicitudRepository.GuardarSeguimientoEnTransaccionAsync(sesion, ambito, contexto, seguimiento, proyeccion.ReservaSeguimiento).ConfigureAwait(false);
        return contexto;
    }

    /// <summary>Retira referencias activas por revocación sin declarar vacío autorizado; conserva auditoría y avanza el cursor atómicamente.</summary>
    /// <param name="sesion">Transacción compartida con la reserva del trabajo fallido.</param>
    /// <param name="ambito">Ámbito original acreditado del evento.</param>
    /// <param name="identidadResuelta">Identidad exacta del contexto admitido.</param>
    /// <param name="evento">Identidad opaca del seguimiento, usada para auditar esta revocación.</param>
    /// <param name="ahora">Instante UTC consultado en MySQL.</param>
    /// <param name="motivo">access_revoked o reconciliation_failed, determinados por el repositorio de seguimiento.</param>
    /// <returns>Tarea completada tras invalidar asociaciones, fragmentos, contexto y checkpoint; no altera datos de negocio.</returns>
    internal static async Task InvalidarContextoSeguimientoAsync(PersistenciaContextoSolicitud.Sesion sesion, StorageProcessingScope ambito,
        string identidadResuelta, string evento, DateTime ahora, string motivo)
    {
        if (motivo is not ("access_revoked" or "reconciliation_failed")) throw new StorageProcessingException("SOLICITUD_INDEXACION_SEGUIMIENTO_INVALIDO");
        var clave = SolicitudContextoReglas.ObtenerClaveContexto(ambito, identidadResuelta);
        var contexto = await ConsultarFilaContextoAsync(sesion, clave).ConfigureAwait(false);
        if (contexto is null) return;
        var revision = contexto.ContextVersion;
        contexto.ContextVersion = checked(revision + 1);
        var actuales = new List<SolicitudDocumentoFila>();
        var origen = "revocation:" + evento + ":" + contexto.ContextVersion;
        foreach (var documento in (await sesion.ConsultarFilasAsync<SolicitudDocumentoFila>(new() { ["context_id"] = contexto.Id }).ConfigureAwait(false))
            .Where(d => ConsultarVinculoVigente(d.MetadataJson)))
        {
            actuales.Add(await GuardarAsociacionAsync(sesion, ambito, origen, contexto,
                new() { Identidad = new(ambito, documento.Gabinete, documento.IdDocumento), Estado = "stale",
                    MotivoDisponibilidad = motivo }, documento, ahora, false).ConfigureAwait(false));
        }
        ActualizarCobertura(contexto, actuales);
        contexto.ContextStatus = "stale";
        contexto.InventoryComplete = false;
        contexto.SourceHash = null;
        contexto.UpdatedAt = ahora;
        contexto.IndexedAt = ahora;
        await sesion.ActualizarFilaAsync(contexto, revision).ConfigureAwait(false);
        var particion = "solicitud-index:" + identidadResuelta;
        var anterior = await SolicitudDocumentalContextEventRepository.ConsultarCheckpointInternoAsync(sesion, ambito,
            particion, "solicitud-index", "revision").ConfigureAwait(false);
        await SolicitudDocumentalContextEventRepository.AvanzarCheckpointAsync(sesion, ambito,
            new() { Particion = particion, Proceso = "solicitud-index", Tipo = "revision", Cursor = contexto.ContextVersion,
                RevisionEsperada = anterior?.Revision ?? 0 }, ahora).ConfigureAwait(false);
    }

    /// <summary>Sustituye punteros y fragmentos y registra la referencia previa antes de confirmarlos.</summary>
    /// <param name="sesion">Sesion de escritura compartida.</param>
    /// <param name="ambito">Ambito acreditado de la identidad documental.</param>
    /// <param name="eventoOrigen">Id upstream reutilizable entre solicitudes.</param>
    /// <param name="contexto">Contexto propietario bloqueado.</param>
    /// <param name="entrada">Nueva asociacion autorizada y sus referencias.</param>
    /// <param name="fila">Asociacion anterior o nula.</param>
    /// <param name="ahora">Fecha UTC del lote.</param>
    /// <param name="vinculado">Indica si la asociacion permanece en el inventario vigente.</param>
    /// <returns>Fila de asociacion actualizada, sin copiar texto del resultado compartido.</returns>
    private static async Task<SolicitudDocumentoFila> GuardarAsociacionAsync(PersistenciaContextoSolicitud.Sesion sesion,
        StorageProcessingScope ambito, string eventoOrigen, SolicitudContextoFila contexto, SolicitudDocumentoProyeccion entrada,
        SolicitudDocumentoFila? fila, DateTime ahora, bool vinculado = true)
    {
        var identidad = StorageProcessingCanonicalIdentity.Document(entrada.Identidad);
        if (fila is not null) ValidarIdentidadOriginal(fila.MetadataJson, identidad.CanonicalBase64);
        var referenciasAnteriores = fila is null ? [] : await sesion.ConsultarFilasAsync<SolicitudFragmentoFila>(new() { ["document_context_id"] = fila.Id }).ConfigureAwait(false);
        var previo = new { SourceVersion = fila?.SourceVersion, ExtractionRef = fila?.ExtractionRef,
            References = referenciasAnteriores.Select(f => new { f.ExtractionRef, f.FragmentId, f.SourceFileRef, f.PageNumber, f.SelectionOrder, f.TokenEstimate }).ToArray() };
        var revision = fila?.ContextVersion ?? 0;
        fila ??= new SolicitudDocumentoFila { ContextId = contexto.Id, SourceKey = identidad.Digest, StableSourceId = identidad.Digest,
            IdDocumento = entrada.Identidad.DocumentId, Gabinete = entrada.Identidad.Cabinet, SourceType = "solicitud", CreatedAt = ahora };
        fila.ContextVersion = checked(revision + 1);
        fila.SourceVersion = entrada.VersionOrigen;
        fila.ExtractionRef = entrada.ReferenciaExtraccion;
        fila.ExtractionStatus = entrada.Estado;
        fila.AvailabilityReason = entrada.MotivoDisponibilidad;
        fila.FragmentCount = entrada.Fragmentos.Count;
        fila.IndexedAt = fila.UpdatedAt = ahora;
        fila.MetadataJson = JsonSerializer.Serialize(new { CanonicalIdentity = identidad.CanonicalBase64, Linked = vinculado });
        if (fila.Id == 0) fila.Id = await sesion.InsertarFilaAsync(fila).ConfigureAwait(false);
        else await sesion.ActualizarFilaAsync(fila, revision).ConfigureAwait(false);
        await sesion.EliminarReferenciasAsync(fila.Id).ConfigureAwait(false);
        foreach (var fragmento in entrada.Fragmentos.OrderBy(f => f.Orden))
            await sesion.InsertarFilaAsync(new SolicitudFragmentoFila { DocumentContextId = fila.Id,
                FragmentKey = StorageProcessingCanonicalIdentity.Encode("solicitud-fragment-v1", fragmento.ReferenciaExtraccion, fragmento.IdFragmento).Digest,
                ExtractionRef = fragmento.ReferenciaExtraccion, FragmentId = fragmento.IdFragmento,
                SourceFileRef = fragmento.ReferenciaArchivo, PageNumber = fragmento.Pagina, SelectionOrder = fragmento.Orden,
                TokenEstimate = fragmento.TokensEstimados, CreatedAt = ahora }).ConfigureAwait(false);
        var claveEvento = StorageProcessingCanonicalIdentity.Encode("solicitud-event-v1", ambito.ScopeKey, eventoOrigen, contexto.ContextKey,
            identidad.Digest, vinculado ? "association" : "unlink");
        await sesion.InsertarFilaAsync(new SolicitudEventoFila { ScopeKey = sesion.ClaveAmbito, EventKey = claveEvento.Digest,
            ContextId = contexto.Id, DocumentContextId = fila.Id, SourceKey = identidad.Digest, SourceVersion = fila.SourceVersion, ExtractionRef = fila.ExtractionRef,
            EventType = vinculado ? "association" : "unlink", EventStatus = "processed",
            PayloadJson = JsonSerializer.Serialize(new { CanonicalIdentity = claveEvento.CanonicalBase64, Previous = previo,
                Current = new { fila.SourceVersion, fila.ExtractionRef, fila.ExtractionStatus, Linked = vinculado,
                    References = entrada.Fragmentos } }), CreatedAt = ahora, UpdatedAt = ahora, ProcessedAt = ahora }).ConfigureAwait(false);
        return fila;
    }

    /// <summary>Calcula contadores excluyentes; metadata indexada nunca convierte un documento en ready.</summary>
    /// <param name="contexto">Fila agregada a actualizar.</param>
    /// <param name="documentos">Asociaciones vigentes y autorizadas de la instantanea.</param>
    private static void ActualizarCobertura(SolicitudContextoFila contexto, IReadOnlyList<SolicitudDocumentoFila> documentos)
    {
        contexto.DocumentsFound = contexto.DocumentsIndexed = documentos.Count;
        contexto.DocumentsReady = documentos.Count(d => d.ExtractionStatus == "ready");
        contexto.DocumentsPending = documentos.Count(d => d.ExtractionStatus == "pending");
        contexto.DocumentsProcessing = documentos.Count(d => d.ExtractionStatus == "processing");
        contexto.DocumentsPaused = documentos.Count(d => d.ExtractionStatus == "paused");
        contexto.DocumentsExcluded = documentos.Count(d => d.ExtractionStatus == "excluded");
        contexto.DocumentsPartial = documentos.Count(d => d.ExtractionStatus == "partial");
        contexto.DocumentsFailed = documentos.Count(d => d.ExtractionStatus == "failed");
        contexto.DocumentsUnsupported = documentos.Count(d => d.ExtractionStatus == "unsupported");
        contexto.DocumentsStale = documentos.Count(d => d.ExtractionStatus == "stale");
        contexto.ContextStatus = !contexto.InventoryComplete ? "partial" : documentos.Count == 0 ? "empty" :
            contexto.DocumentsReady == documentos.Count ? "ready" : contexto.DocumentsFailed == documentos.Count ? "failed" :
            contexto.DocumentsStale == documentos.Count ? "stale" : "partial";
    }

    /// <summary>Busca el contexto por digest y verifica la representacion original conservada.</summary>
    /// <param name="sesion">Sesion cuyo ambito se impone al filtro.</param>
    /// <param name="clave">Identidad canonica completa esperada.</param>
    /// <returns>Contexto bloqueado o nulo.</returns>
    private static async Task<SolicitudContextoFila?> ConsultarFilaContextoAsync(PersistenciaContextoSolicitud.Sesion sesion, StorageProcessingCanonicalKey clave)
    {
        var fila = (await sesion.ConsultarFilasAsync<SolicitudContextoFila>(new() { ["context_key"] = clave.Digest }, 2).ConfigureAwait(false)).SingleOrDefault();
        if (fila is not null) ValidarIdentidadOriginal(fila.MetadataJson, clave.CanonicalBase64);
        return fila;
    }

    /// <summary>Rechaza un digest coincidente si su identidad original difiere o falta.</summary>
    /// <param name="json">Metadata controlada escrita por esta persistencia.</param>
    /// <param name="original">Representacion canonica exacta esperada.</param>
    internal static void ValidarIdentidadOriginal(string? json, string original)
    {
        using var documento = JsonDocument.Parse(json ?? "{}");
        if (!documento.RootElement.TryGetProperty("CanonicalIdentity", out var identidad) || identidad.GetString() != original)
            throw new StorageProcessingException("SOLICITUD_CONTEXTO_IDENTIDAD_CONFLICTO");
    }

    /// <summary>Identifica asociaciones aun vigentes; ausencia de marca no se interpreta como autorizacion.</summary>
    /// <param name="json">Metadata controlada de la asociacion.</param>
    /// <returns>Verdadero exclusivamente cuando Linked es true.</returns>
    private static bool ConsultarVinculoVigente(string? json)
    {
        using var documento = JsonDocument.Parse(json ?? "{}");
        return documento.RootElement.TryGetProperty("Linked", out var vinculo) && vinculo.ValueKind == JsonValueKind.True;
    }
}
