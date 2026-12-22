using System.Text.Json;
using MiApp.Models.Models.DocumentProcessing.IntegracionAlmacenamientoContextoSolicitud;
using MiApp.Models.Models.GestionCorrespondencia.GestionSolicitud.AgentContext;
using MiApp.Repository.DataAccess;
using MiApp.Repository.Repositorio.DataAccess;

namespace MiApp.Repository.Repositorio.GestionCorrespondencia.GestionSolicitud.AgentContext;

/// <summary>Recupera seguimiento de contextos admitidos, reutilizando eventos y leases de SCRUM432.</summary>
public interface ISeguimientoIndexacionSolicitudRepository
{
    /// <summary>Reserva el siguiente evento vencido o recupera un lease expirado.</summary>
    /// <param name="ambito">Base y ámbito configurados por servidor.</param>
    /// <param name="propietario">Identificador opaco único de esta reserva.</param>
    /// <param name="cancelacion">Cancelación de lectura y escritura.</param>
    /// <returns>Trabajo reservado durante 120 segundos o null si no hay pendientes vencidos.</returns>
    Task<SolicitudTrabajoIndexacion?> ReservarSiguienteAsync(StorageProcessingScope ambito, string propietario, CancellationToken cancelacion = default);

    /// <summary>Programa reintento o invalida el contexto ante revocación, sin convertir el fallo en inventario vacío.</summary>
    /// <param name="ambito">Ámbito propietario del evento.</param>
    /// <param name="trabajo">Reserva que debe seguir vigente.</param>
    /// <param name="revocado">True cuando el dominio acredita rechazo de autorización o desaparición del contexto.</param>
    /// <param name="cancelacion">Cancelación de la transacción.</param>
    /// <returns>True si la reserva seguía vigente y se conservó el resultado; false si otro worker la recuperó.</returns>
    Task<bool> RegistrarFalloAsync(StorageProcessingScope ambito, SolicitudTrabajoIndexacion trabajo, bool revocado, CancellationToken cancelacion = default);
}

/// <summary>Mantiene un seguimiento por contexto en la tabla de eventos existente; no admite otra cola OCR.</summary>
/// <param name="conexiones">Factoría existente de aliases del servidor.</param>
/// <param name="motor">Motor Dapper transaccional compartido.</param>
public sealed class SeguimientoIndexacionSolicitudRepository(IDbConnectionFactory conexiones, IDapperCrudEngine motor)
    : ISeguimientoIndexacionSolicitudRepository
{
    internal const string TipoEvento = "solicitud-reconcile";
    private readonly PersistenciaContextoSolicitud _persistencia = new(conexiones, motor);

    private sealed class CargaSeguimiento
    {
        public required string CanonicalIdentity { get; init; }
        public required string IdentidadResuelta { get; init; }
        public required SolicitudSeguimientoIndexacion Seguimiento { get; init; }
        public long Ciclo { get; set; } = 1;
    }

    /// <summary>Bloquea y reserva un único evento vencido usando el reloj de MySQL, incluidas reservas abandonadas.</summary>
    /// <param name="ambito">Base y ámbito acreditados.</param>
    /// <param name="propietario">Identificador único de reserva, sin datos personales.</param>
    /// <param name="cancelacion">Cancelación de la transacción.</param>
    /// <returns>Evento reservado y referencias de entrada, o null; conserva la causa de persistencia.</returns>
    public Task<SolicitudTrabajoIndexacion?> ReservarSiguienteAsync(StorageProcessingScope ambito, string propietario, CancellationToken cancelacion = default)
    {
        SolicitudContextoReglas.ValidarReferencia(propietario, 120);
        return _persistencia.EjecutarTransaccionAsync<SolicitudTrabajoIndexacion?>(ambito, async sesion =>
        {
            var fila = await sesion.ConsultarSeguimientoVencidoAsync().ConfigureAwait(false);
            if (fila is null) return null;
            var ahora = await sesion.ObtenerHoraServidorAsync().ConfigureAwait(false);
            CargaSeguimiento carga;
            try { carga = LeerCargaSeguimiento(fila, ambito); }
            catch (Exception error) when (error is JsonException or StorageProcessingException)
            {
                fila.EventStatus = "failed"; fila.ErrorCode = "SOLICITUD_INDEXACION_SEGUIMIENTO_INVALIDO";
                fila.ErrorMessage = null; fila.LeaseOwner = null; fila.LeaseUntil = null; fila.UpdatedAt = ahora;
                await sesion.ActualizarEventoSeguimientoAsync(fila).ConfigureAwait(false);
                return null;
            }
            fila.EventStatus = "processing";
            fila.LeaseOwner = propietario;
            fila.LeaseUntil = ahora.AddSeconds(120);
            fila.UpdatedAt = ahora;
            await sesion.ActualizarEventoSeguimientoAsync(fila).ConfigureAwait(false);
            return new() { Evento = fila, IdentidadResuelta = carga.IdentidadResuelta, Seguimiento = carga.Seguimiento, Ciclo = carga.Ciclo };
        }, cancelacion);
    }

    /// <summary>Conserva el fallo sin su mensaje privado y deja vencer la reserva si el proceso fue cancelado.</summary>
    /// <param name="ambito">Ámbito del trabajo.</param>
    /// <param name="trabajo">Reserva original para comprobar propietario y ciclo.</param>
    /// <param name="revocado">Permiso retirado o contexto ya inexistente, acreditado por el resolutor.</param>
    /// <param name="cancelacion">Cancelación de la escritura.</param>
    /// <returns>False ante lease perdido; true tras reintento durable o invalidación confirmada.</returns>
    public Task<bool> RegistrarFalloAsync(StorageProcessingScope ambito, SolicitudTrabajoIndexacion trabajo, bool revocado, CancellationToken cancelacion = default) =>
        _persistencia.EjecutarTransaccionAsync(ambito, async sesion =>
        {
            var fila = (await sesion.ConsultarFilasAsync<SolicitudEventoFila>(new() { ["id"] = trabajo.Evento.Id, ["event_type"] = TipoEvento }, 2).ConfigureAwait(false)).SingleOrDefault();
            var ahora = await sesion.ObtenerHoraServidorAsync().ConfigureAwait(false);
            if (fila is null || fila.EventStatus != "processing" || fila.LeaseOwner != trabajo.Evento.LeaseOwner
                || (fila.LeaseUntil is null || fila.LeaseUntil <= ahora) || LeerCargaSeguimiento(fila, ambito).Ciclo != trabajo.Ciclo) return false;
            fila.RetryCount = checked(fila.RetryCount + 1);
            fila.ErrorCode = revocado ? "SOLICITUD_INDEXACION_ACTOR_REVOCADO" : "SOLICITUD_INDEXACION_REINTENTO";
            fila.ErrorMessage = null;
            fila.EventStatus = revocado || fila.RetryCount >= 5 ? "failed" : "pending";
            fila.NextAttemptAt = ahora.AddSeconds(60);
            fila.LeaseOwner = null;
            fila.LeaseUntil = null;
            fila.UpdatedAt = ahora;
            if (revocado || fila.EventStatus == "failed")
                await SolicitudDocumentalContextIndexRepository.InvalidarContextoSeguimientoAsync(sesion, ambito, trabajo.IdentidadResuelta, fila.EventKey, ahora,
                    revocado ? "access_revoked" : "reconciliation_failed").ConfigureAwait(false);
            await sesion.ActualizarEventoSeguimientoAsync(fila).ConfigureAwait(false);
            return true;
        }, cancelacion);

    /// <summary>Registra o conserva el seguimiento dentro del commit del inventario autorizado, cerrando la carrera con la finalización OCR.</summary>
    /// <param name="sesion">Transacción propietaria de contexto, asociaciones, auditoría y checkpoint.</param>
    /// <param name="ambito">Ámbito autorizado del contexto.</param>
    /// <param name="contexto">Contexto cuya identidad ya está reservada.</param>
    /// <param name="seguimiento">Referencias y actor mínimos validados por el indexador.</param>
    /// <param name="reserva">Reserva opcional del worker; null durante admisión inicial.</param>
    /// <returns>Tarea completada con seguimiento durable; la reserva perdida impide confirmar la proyección.</returns>
    internal static async Task GuardarSeguimientoEnTransaccionAsync(PersistenciaContextoSolicitud.Sesion sesion, StorageProcessingScope ambito,
        SolicitudContextoFila contexto, SolicitudSeguimientoIndexacion seguimiento, SolicitudLeaseIndexacion? reserva)
    {
        var clave = StorageProcessingCanonicalIdentity.Encode("solicitud-seguimiento-v1", ambito.ScopeKey, contexto.ContextKey);
        var fila = (await sesion.ConsultarFilasAsync<SolicitudEventoFila>(new() { ["event_key"] = clave.Digest }, 2).ConfigureAwait(false)).SingleOrDefault();
        var ahora = await sesion.ObtenerHoraServidorAsync().ConfigureAwait(false);
        if (fila is not null)
        {
            var anterior = LeerCargaSeguimiento(fila, ambito);
            if (JsonSerializer.Serialize(anterior.Seguimiento) != JsonSerializer.Serialize(seguimiento))
                throw new StorageProcessingException("SOLICITUD_INDEXACION_SEGUIMIENTO_CONFLICTO");
            if (reserva is null)
            {
                // Una nueva proyección autorizada puede reactivar un seguimiento detenido, sin robar un lease vigente.
                if (fila.EventStatus == "failed")
                {
                    fila.EventStatus = "pending"; fila.RetryCount = 0; fila.NextAttemptAt = ahora;
                    fila.ErrorCode = null; fila.ErrorMessage = null; fila.UpdatedAt = ahora;
                    await sesion.ActualizarEventoSeguimientoAsync(fila).ConfigureAwait(false);
                }
                return;
            }
            if (fila.Id != reserva.EventoId || fila.EventStatus != "processing" || fila.LeaseOwner != reserva.Propietario
                || (fila.LeaseUntil is null || fila.LeaseUntil <= ahora) || anterior.Ciclo != reserva.Ciclo)
                throw new StorageProcessingException("SOLICITUD_INDEXACION_LEASE_PERDIDO");
            anterior.Ciclo = checked(anterior.Ciclo + 1);
            fila.PayloadJson = JsonSerializer.Serialize(anterior);
            fila.EventStatus = "pending"; fila.RetryCount = 0; fila.ErrorCode = null; fila.ErrorMessage = null;
            fila.ProcessedAt = fila.UpdatedAt = ahora; fila.NextAttemptAt = ahora.AddSeconds(60);
            fila.LeaseOwner = null; fila.LeaseUntil = null;
            await sesion.ActualizarEventoSeguimientoAsync(fila).ConfigureAwait(false);
            return;
        }
        if (reserva is not null) throw new StorageProcessingException("SOLICITUD_INDEXACION_LEASE_PERDIDO");
        await sesion.InsertarFilaAsync(new SolicitudEventoFila { ScopeKey = sesion.ClaveAmbito, EventKey = clave.Digest,
            ContextId = contexto.Id, EventType = TipoEvento, EventStatus = "pending", CreatedAt = ahora, UpdatedAt = ahora,
            NextAttemptAt = ahora, PayloadJson = JsonSerializer.Serialize(new CargaSeguimiento { CanonicalIdentity = clave.CanonicalBase64,
                IdentidadResuelta = contexto.SolicitudIdentity, Seguimiento = seguimiento }) }).ConfigureAwait(false);
    }

    /// <summary>Valida la identidad original y la forma mínima del sobre retenido, sin usarlo como autorización.</summary>
    /// <param name="fila">Evento recuperado dentro del ámbito.</param>
    /// <param name="ambito">Ámbito original para contrastar identidad de contexto/evento.</param>
    /// <returns>Sobre versionado válido; metadata corrupta provoca error controlado.</returns>
    private static CargaSeguimiento LeerCargaSeguimiento(SolicitudEventoFila fila, StorageProcessingScope ambito)
    {
        var carga = JsonSerializer.Deserialize<CargaSeguimiento>(fila.PayloadJson ?? "")
            ?? throw new StorageProcessingException("SOLICITUD_INDEXACION_SEGUIMIENTO_INVALIDO");
        var contexto = SolicitudContextoReglas.ObtenerClaveContexto(ambito, carga.IdentidadResuelta);
        var clave = StorageProcessingCanonicalIdentity.Encode("solicitud-seguimiento-v1", ambito.ScopeKey, contexto.Digest);
        if (fila.EventType != TipoEvento || fila.EventKey != clave.Digest || fila.ContextId is not > 0 || carga.CanonicalIdentity != clave.CanonicalBase64
            || carga.Ciclo < 1 || carga.Seguimiento.UsuarioGestion <= 0 || carga.Seguimiento.UsuarioDocumental <= 0
            || carga.Seguimiento.Empresa <= 0 || carga.Seguimiento.Modulo <= 0)
            throw new StorageProcessingException("SOLICITUD_INDEXACION_SEGUIMIENTO_INVALIDO");
        return carga;
    }
}
