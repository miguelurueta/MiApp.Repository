using MiApp.Models.Models.Administracion.Seguridad.Rbac;
using MiApp.Repository.DataAccess;

namespace MiApp.Repository.Repositorio.Administracion.Seguridad.Rbac;

/// <summary>Persiste exclusivamente concesiones permiso-perfil usando el registro transaccional compartido.</summary>
public interface IRbacPermisosPerfilRepository
{
    /// <summary>Reautoriza, reproduce una intención previa o decide y confirma relación y evento conjuntamente.</summary>
    /// <param name="contexto">Actor y base acreditados en servidor.</param>
    /// <param name="comando">Intención canónica de la familia perfil_permiso.</param>
    /// <param name="requestId">Correlación del intento HTTP actual.</param>
    /// <param name="decidir">Reglas puras sobre los recursos leídos bajo exclusión.</param>
    /// <param name="cancellationToken">Cancelación cooperativa anterior al commit.</param>
    /// <returns>Resultado durable confirmado o reproducido sin repetir el cambio.</returns>
    Task<RbacComandoConfirmado> EjecutarCambioPermisoPerfilRbacAsync(
        RbacAdministracionContexto contexto, RbacComandoCompartido comando, string requestId,
        Func<RbacEstadoPermisoPerfil, RbacResultadoComando> decidir, CancellationToken cancellationToken = default);
}

/// <summary>Usa SQL fijo y parametrizado; no crea capacidades ni escribe usuarios, perfiles o menús.</summary>
/// <param name="registro">Unidad compartida de autorización, serialización, idempotencia y auditoría.</param>
public sealed class RbacPermisosPerfilRepository(IRbacRegistroComandoRepository registro) : IRbacPermisosPerfilRepository
{
    /// <summary>Lee el recurso después de reautorizar y solo modifica la relación cuando la decisión indica un cambio.</summary>
    /// <param name="contexto">Actor y ámbito acreditados.</param>
    /// <param name="comando">Asignación/reactivación o revocación con expectativa.</param>
    /// <param name="requestId">Correlación actual; no reemplaza la del evento reproducido.</param>
    /// <param name="decidir">Valida existencia, estados, delegación y expectativa antes del DML.</param>
    /// <param name="cancellationToken">Cancelación de la unidad compartida.</param>
    /// <returns>Resultado confirmado o replay, incluidos comandos exitosos sin cambios.</returns>
    public Task<RbacComandoConfirmado> EjecutarCambioPermisoPerfilRbacAsync(
        RbacAdministracionContexto contexto, RbacComandoCompartido comando, string requestId,
        Func<RbacEstadoPermisoPerfil, RbacResultadoComando> decidir, CancellationToken cancellationToken = default)
        => registro.AplicarOReproducirComandoRbacAuditadoAsync(contexto, comando, requestId, async sesion =>
        {
            var estado = await LeerRelacionPermisoPerfilBloqueadaRbacAsync(sesion, comando).ConfigureAwait(false);
            var resultado = decidir(estado);
            if (resultado.CambioAplicado)
                await AplicarTransicionPermisoPerfilRbacAsync(sesion, comando, estado).ConfigureAwait(false);
            return resultado;
        }, cancellationToken);

    /// <summary>Resuelve códigos exactos del destino y lee membresías y relación actuales bajo el cerrojo RBAC común.</summary>
    /// <param name="sesion">Recursos prestados de la unidad; este repositorio no los confirma ni cierra.</param>
    /// <param name="comando">Códigos de perfil y permiso validados por el caso de uso.</param>
    /// <returns>Recursos opcionales y conteo de miembros activos; la capa de negocio clasifica ausencias.</returns>
    private static async Task<RbacEstadoPermisoPerfil> LeerRelacionPermisoPerfilBloqueadaRbacAsync(
        RbacSesionRepositorio sesion, RbacComandoCompartido comando)
    {
        var perfiles = await sesion.ConsultarFilasRbacEnTransaccionAsync<RbacPerfilGestion>(new QueryOptions
        {
            TableName = "adm_perfil", RawSelect = "id_perfil AS Id,codigo AS Codigo,activo AS Activo",
            RawConditions = ["WHERE BINARY codigo=BINARY @codigo"],
            RawParameters = new() { ["codigo"] = comando.PerfilCodigo }, Limit = 2
        }, true).ConfigureAwait(false);
        var permisos = await sesion.ConsultarFilasRbacEnTransaccionAsync<RbacPermisoGestion>(new QueryOptions
        {
            TableName = "adm_permiso", RawSelect = "id_permiso AS Id,codigo AS Codigo,activo AS Activo",
            RawConditions = ["WHERE BINARY codigo=BINARY @codigo"],
            RawParameters = new() { ["codigo"] = comando.PermisoCodigo! }, Limit = 2
        }, true).ConfigureAwait(false);
        var perfil = perfiles.SingleOrDefault();
        var permiso = permisos.SingleOrDefault();
        if (perfil is null)
            return new() { Perfil = perfil, Permiso = permiso };
        var relaciones = permiso is null ? [] : await sesion.ConsultarFilasRbacEnTransaccionAsync<RbacConcesionGestion>(new QueryOptions
        {
            TableName = "adm_perfil_permiso",
            RawSelect = "id_perfil AS PerfilId,id_permiso AS PermisoId,activo AS Activo,asignado_en AS AsignadoEn,asignado_por AS AsignadoPor",
            Filters = new() { ["id_perfil"] = perfil.Id, ["id_permiso"] = permiso.Id }, Limit = 2
        }, true).ConfigureAwait(false);
        var miembros = await sesion.ConsultarFilasRbacEnTransaccionAsync<RbacValorNumerico>(new QueryOptions
        {
            TableName = "adm_usuario_perfil", RawSelect = "id_Remit_Dest_Int AS Valor",
            Filters = new() { ["id_perfil"] = perfil.Id, ["activo"] = 1 }
        }, true).ConfigureAwait(false);
        return new()
        {
            Perfil = perfil, Permiso = permiso, Relacion = relaciones.SingleOrDefault(),
            PerfilDelActor = miembros.Any(m => m.Valor == sesion.Contexto.ActorId),
            UsuariosAfectados = miembros.Length
        };
    }

    /// <summary>Crea/reactiva con autoría nueva o revoca conservando la autoría de asignación; nunca borra la relación.</summary>
    /// <param name="sesion">Misma conexión y transacción del evento.</param>
    /// <param name="comando">Operación ya validada bajo exclusión.</param>
    /// <param name="estado">IDs reales y relación anterior de esta base.</param>
    /// <returns>Tarea completada si se escribió exactamente una relación.</returns>
    private static async Task AplicarTransicionPermisoPerfilRbacAsync(
        RbacSesionRepositorio sesion, RbacComandoCompartido comando, RbacEstadoPermisoPerfil estado)
    {
        var filtros = new Dictionary<string, object>
        {
            ["id_perfil"] = estado.Perfil!.Id, ["id_permiso"] = estado.Permiso!.Id
        };
        var valores = new Dictionary<string, object> { ["activo"] = comando.Operacion == "asignar" };
        if (comando.Operacion == "asignar")
        {
            valores["asignado_en"] = DateTime.UtcNow;
            valores["asignado_por"] = sesion.Contexto.ActorId;
            if (estado.Relacion is null)
            {
                await sesion.InsertarRecursoGestionRbacEnTransaccionAsync("adm_perfil_permiso",
                    filtros.Concat(valores).ToDictionary(p => p.Key, p => (object?)p.Value)).ConfigureAwait(false);
                return;
            }
        }
        if (!await sesion.ActualizarCamposRecursoRbacEnTransaccionAsync(new QueryOptions
        {
            TableName = "adm_perfil_permiso", Filters = filtros, UpdateValues = valores
        }).ConfigureAwait(false))
            throw new RbacAdministracionException("RBAC_ESTADO_EN_CONFLICTO", "concurrencia", "actualizar_concesion");
    }
}
