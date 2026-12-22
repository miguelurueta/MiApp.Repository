using System.Text.Json;
using MiApp.Models.Models.DocumentProcessing.IntegracionAlmacenamientoContextoSolicitud;
using MiApp.Models.Models.GestionCorrespondencia.GestionSolicitud.AgentContext;
using MiApp.Repository.DataAccess;
using MiApp.Repository.Repositorio.DataAccess;

namespace MiApp.Repository.Repositorio.GestionCorrespondencia.GestionSolicitud.AgentContext;

/// <summary>Consulta interna de auditoria y checkpoints; no autoriza solicitudes HTTP.</summary>
public interface ISolicitudDocumentalContextEventRepository
{
    /// <summary>Consulta auditoria exclusivamente del contexto existente en el ambito indicado.</summary>
    /// <param name="ambito">Ambito acreditado por el consumidor interno.</param>
    /// <param name="identidadResuelta">Identidad canonica del contexto.</param>
    /// <param name="cancelacion">Cancelacion de la consulta.</param>
    /// <returns>Eventos del contexto; vacio si este no existe. Limite interno de 2000 eventos.</returns>
    Task<IReadOnlyList<SolicitudEventoFila>> ConsultarEventosAsync(StorageProcessingScope ambito, string identidadResuelta, CancellationToken cancelacion = default);

    /// <summary>Consulta un cursor segregado por ambito, particion, proceso y tipo.</summary>
    /// <param name="ambito">Ambito acreditado.</param>
    /// <param name="particion">Particion opaca de reconciliacion.</param>
    /// <param name="proceso">Proceso propietario del cursor.</param>
    /// <param name="tipo">Tipo de checkpoint.</param>
    /// <param name="cancelacion">Cancelacion de la consulta.</param>
    /// <returns>Checkpoint actual o nulo si no existe.</returns>
    Task<SolicitudCheckpointFila?> ConsultarCheckpointAsync(StorageProcessingScope ambito, string particion, string proceso, string tipo, CancellationToken cancelacion = default);
    /// <summary>Consulta el evento exacto de proyección sin cargar ni limitar toda la auditoría del contexto.</summary>
    /// <param name="ambito">Ámbito acreditado del productor.</param>
    /// <param name="identidadResuelta">Identidad opaca estable del contexto.</param>
    /// <param name="eventoOrigen">Evento estable del invocador.</param>
    /// <param name="cancelacion">Cancelación de lectura.</param>
    /// <returns>Evento confirmado equivalente o null; conserva causas de persistencia.</returns>
    Task<SolicitudEventoFila?> ConsultarEventoOrigenAsync(StorageProcessingScope ambito, string identidadResuelta, string eventoOrigen, CancellationToken cancelacion = default);
}

/// <summary>Consulta eventos y mantiene checkpoints en la transaccion de proyeccion.</summary>
/// <param name="conexiones">Factoria de aliases ya configurados.</param>
/// <param name="motor">Motor compartido de lecturas y escrituras.</param>
public sealed class SolicitudDocumentalContextEventRepository(IDbConnectionFactory conexiones, IDapperCrudEngine motor) : ISolicitudDocumentalContextEventRepository
{
    /// <summary>Consulta el evento exacto de proyección sin cargar ni limitar toda la auditoría del contexto.</summary>
    /// <param name="ambito">Ámbito acreditado del productor.</param>
    /// <param name="identidadResuelta">Identidad opaca estable del contexto.</param>
    /// <param name="eventoOrigen">Evento estable del invocador.</param>
    /// <param name="cancelacion">Cancelación de lectura.</param>
    /// <returns>Evento confirmado equivalente o null; conserva causas de persistencia.</returns>
    public Task<SolicitudEventoFila?> ConsultarEventoOrigenAsync(StorageProcessingScope ambito, string identidadResuelta, string eventoOrigen, CancellationToken cancelacion = default) =>
        _persistencia.EjecutarTransaccionAsync(ambito, async sesion =>
        {
            var contexto = SolicitudContextoReglas.ObtenerClaveContexto(ambito, identidadResuelta);
            var evento = StorageProcessingCanonicalIdentity.Encode("solicitud-event-v1", ambito.ScopeKey,
                SolicitudContextoReglas.ValidarReferencia(eventoOrigen), contexto.Digest, "projection");
            var fila = (await sesion.ConsultarFilasAsync<SolicitudEventoFila>(new() { ["event_key"] = evento.Digest }, 2).ConfigureAwait(false)).SingleOrDefault();
            if (fila is not null) SolicitudDocumentalContextIndexRepository.ValidarIdentidadOriginal(fila.PayloadJson, evento.CanonicalBase64);
            return fila;
        }, cancelacion);

    private readonly PersistenciaContextoSolicitud _persistencia = new(conexiones, motor);

    /// <summary>Devuelve auditoria del contexto validando su identidad original ante colisiones.</summary>
    /// <param name="ambito">Ambito confiable del caso de uso.</param>
    /// <param name="identidadResuelta">Identidad canonica resuelta fuera del repositorio.</param>
    /// <param name="cancelacion">Token de cancelacion.</param>
    /// <returns>Eventos ordenados por identidad o lista vacia; exceso de 2000 produce error controlado.</returns>
    public Task<IReadOnlyList<SolicitudEventoFila>> ConsultarEventosAsync(StorageProcessingScope ambito, string identidadResuelta, CancellationToken cancelacion = default) =>
        _persistencia.EjecutarTransaccionAsync<IReadOnlyList<SolicitudEventoFila>>(ambito, async sesion =>
        {
            var clave = SolicitudContextoReglas.ObtenerClaveContexto(ambito, identidadResuelta);
            var contexto = (await sesion.ConsultarFilasAsync<SolicitudContextoFila>(new() { ["context_key"] = clave.Digest }, 2).ConfigureAwait(false)).SingleOrDefault();
            if (contexto is null) return Array.Empty<SolicitudEventoFila>();
            SolicitudDocumentalContextIndexRepository.ValidarIdentidadOriginal(contexto.MetadataJson, clave.CanonicalBase64);
            return await sesion.ConsultarFilasAsync<SolicitudEventoFila>(new() { ["context_id"] = contexto.Id }).ConfigureAwait(false);
        }, cancelacion);

    /// <summary>Lee el cursor de una particion sin compartir estado entre ambitos o procesos.</summary>
    /// <param name="ambito">Ambito confiable.</param>
    /// <param name="particion">Identidad opaca de particion.</param>
    /// <param name="proceso">Proceso propietario.</param>
    /// <param name="tipo">Tipo del checkpoint.</param>
    /// <param name="cancelacion">Token de cancelacion.</param>
    /// <returns>Fila de checkpoint o nulo.</returns>
    public Task<SolicitudCheckpointFila?> ConsultarCheckpointAsync(StorageProcessingScope ambito, string particion, string proceso, string tipo, CancellationToken cancelacion = default) =>
        _persistencia.EjecutarTransaccionAsync(ambito, sesion => ConsultarCheckpointInternoAsync(sesion, ambito, particion, proceso, tipo), cancelacion);

    /// <summary>Busca un checkpoint y verifica identidad original antes de leerlo o actualizarlo.</summary>
    /// <param name="sesion">Sesion de la transaccion propietaria.</param>
    /// <param name="ambito">Ambito original para derivar identidad.</param>
    /// <param name="particion">Particion opaca validada.</param>
    /// <param name="proceso">Proceso propietario.</param>
    /// <param name="tipo">Tipo de checkpoint.</param>
    /// <returns>Checkpoint bloqueado o nulo.</returns>
    internal static async Task<SolicitudCheckpointFila?> ConsultarCheckpointInternoAsync(PersistenciaContextoSolicitud.Sesion sesion,
        StorageProcessingScope ambito, string particion, string proceso, string tipo)
    {
        var clave = StorageProcessingCanonicalIdentity.Encode("solicitud-partition-v1", ambito.ScopeKey, SolicitudContextoReglas.ValidarReferencia(particion));
        var fila = (await sesion.ConsultarFilasAsync<SolicitudCheckpointFila>(new()
        {
            ["partition_key"] = clave.Digest, ["process_name"] = SolicitudContextoReglas.ValidarReferencia(proceso, 80),
            ["checkpoint_type"] = SolicitudContextoReglas.ValidarReferencia(tipo, 40)
        }, 2).ConfigureAwait(false)).SingleOrDefault();
        if (fila is not null) SolicitudDocumentalContextIndexRepository.ValidarIdentidadOriginal(fila.MetadataJson, clave.CanonicalBase64);
        return fila;
    }

    /// <summary>Avanza un cursor solo dentro del lote exitoso, con revision y sin retroceso.</summary>
    /// <param name="sesion">Sesion compartida con documentos, referencias y eventos.</param>
    /// <param name="ambito">Ambito original acreditado.</param>
    /// <param name="avance">Nuevo cursor y revision esperada de la particion.</param>
    /// <param name="ahora">Fecha UTC comun del lote.</param>
    /// <returns>Tarea completada tras insertar o actualizar el checkpoint en la transaccion aun no confirmada.</returns>
    internal static async Task AvanzarCheckpointAsync(PersistenciaContextoSolicitud.Sesion sesion, StorageProcessingScope ambito,
        SolicitudCheckpointAvance avance, DateTime ahora)
    {
        var clave = StorageProcessingCanonicalIdentity.Encode("solicitud-partition-v1", ambito.ScopeKey, avance.Particion);
        var fila = await ConsultarCheckpointInternoAsync(sesion, ambito, avance.Particion, avance.Proceso, avance.Tipo).ConfigureAwait(false);
        if ((fila?.Revision ?? 0) != avance.RevisionEsperada)
            throw new StorageProcessingException("SOLICITUD_CONTEXTO_CHECKPOINT_CONFLICTO");
        if (fila is not null)
        {
            using var cursorAnterior = JsonDocument.Parse(fila.CursorJson!);
            if (avance.Cursor < cursorAnterior.RootElement.GetProperty("Cursor").GetInt64())
                throw new StorageProcessingException("SOLICITUD_CONTEXTO_CURSOR_RETROCESO");
        }
        var anterior = fila?.Revision ?? 0;
        fila ??= new SolicitudCheckpointFila { ScopeKey = sesion.ClaveAmbito, PartitionKey = clave.Digest,
            ProcessName = avance.Proceso, CheckpointType = avance.Tipo, CreatedAt = ahora,
            MetadataJson = JsonSerializer.Serialize(new { CanonicalIdentity = clave.CanonicalBase64 }) };
        fila.CursorJson = JsonSerializer.Serialize(new { avance.Cursor });
        fila.Revision = checked(anterior + 1);
        fila.LastProcessedAt = fila.UpdatedAt = ahora;
        fila.Status = "active";
        if (fila.Id == 0) fila.Id = await sesion.InsertarFilaAsync(fila).ConfigureAwait(false);
        else await sesion.ActualizarFilaAsync(fila, anterior, "revision").ConfigureAwait(false);
    }
}
