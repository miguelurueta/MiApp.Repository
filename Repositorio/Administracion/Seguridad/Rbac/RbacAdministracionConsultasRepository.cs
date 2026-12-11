using MiApp.Models.Models.Administracion.Seguridad.Rbac;
using MiApp.Repository.DataAccess;

namespace MiApp.Repository.Repositorio.Administracion.Seguridad.Rbac;

/// <summary>Consultas administrativas sobre una unidad autorizada; no expone QueryOptions a HTTP.</summary>
public interface IRbacAdministracionConsultasRepository
{
    /// <summary>Obtiene conteo y página bajo el mismo snapshot después de comprobar autoridad vigente.</summary>
    /// <param name="contexto">Actor y base acreditados en servidor.</param>
    /// <param name="criterios">Ruta y filtros previamente validados.</param>
    /// <param name="cancellationToken">Cancelación cooperativa de la unidad.</param>
    /// <returns>Página de modelos internos o fallo controlado que conserva causa.</returns>
    Task<RbacConsultaPagina> ConsultarProyeccionAdministrativaRbacAsync(RbacAdministracionContexto contexto, RbacConsultaCriterios criterios,
        CancellationToken cancellationToken = default);
}

/// <summary>Construye exclusivamente SQL/identificadores fijos y parámetros separados en el repositorio.</summary>
/// <param name="unidad">Unidad transaccional común con autorización vigente.</param>
public sealed class RbacAdministracionConsultasRepository(IRbacUnidadTrabajo unidad) : IRbacAdministracionConsultasRepository
{
    private const string PerfilSelect = "adm_perfil.id_perfil AS Id,adm_perfil.codigo AS Codigo,adm_perfil.nombre AS Nombre,adm_perfil.descripcion AS Descripcion,adm_perfil.activo AS Activo,adm_perfil.creado_en AS CreadoEn,adm_perfil.creado_por AS CreadoPor,adm_perfil.actualizado_en AS ActualizadoEn,adm_perfil.actualizado_por AS ActualizadoPor" + "," +
        "(SELECT COUNT(*) FROM adm_perfil_permiso cp WHERE cp.id_perfil=adm_perfil.id_perfil) AS PermisosVinculados," +
        "(SELECT COUNT(*) FROM adm_perfil_permiso cp JOIN adm_permiso p ON p.id_permiso=cp.id_permiso WHERE cp.id_perfil=adm_perfil.id_perfil AND cp.activo=1 AND p.activo=1) AS PermisosActivos," +
        "(SELECT COUNT(*) FROM adm_usuario_perfil cu WHERE cu.id_perfil=adm_perfil.id_perfil) AS UsuariosVinculados," +
        "(SELECT COUNT(*) FROM adm_usuario_perfil cu JOIN remit_dest_interno u ON u.id_Remit_Dest_Int=cu.id_Remit_Dest_Int WHERE cu.id_perfil=adm_perfil.id_perfil AND cu.activo=1 AND u.Estado_Usuario=1) AS UsuariosActivos";
    private const string PermisoSelect = "adm_permiso.id_permiso AS Id,adm_permiso.codigo AS Codigo,adm_permiso.nombre AS Nombre,adm_permiso.descripcion AS Descripcion,adm_permiso.modulo AS Modulo,adm_permiso.activo AS Activo";
    private const string PerfilJoin = "JOIN adm_perfil ON adm_perfil.id_perfil=adm_perfil_permiso.id_perfil";
    private const string PermisoJoin = "JOIN adm_permiso ON adm_permiso.id_permiso=adm_perfil_permiso.id_permiso";
    private const string UsuarioPerfilJoin = "JOIN adm_usuario_perfil ON adm_usuario_perfil.id_perfil=adm_perfil.id_perfil";
    private const string UsuarioJoin = "JOIN remit_dest_interno ON remit_dest_interno.id_Remit_Dest_Int=adm_usuario_perfil.id_Remit_Dest_Int";
    private const string RelacionUsuarioSelect = "adm_usuario_perfil.activo AS RelacionActiva,adm_usuario_perfil.asignado_en AS AsignadoEn,adm_usuario_perfil.asignado_por AS AsignadoPor,adm_usuario_perfil.revocado_en AS RevocadoEn,adm_usuario_perfil.revocado_por AS RevocadoPor,adm_usuario_perfil.id_Remit_Dest_Int AS UsuarioId,(remit_dest_interno.Estado_Usuario=1) AS UsuarioActivo";

    /// <summary>Reautoriza y pagina; auditoría usa capacidad independiente de las demás consultas.</summary>
    /// <param name="contexto">Ámbito acreditado.</param>
    /// <param name="criterios">Criterios cerrados del servicio.</param>
    /// <param name="cancellationToken">Cancelación de la lectura.</param>
    /// <returns>Página con total real del filtro y orígenes completos cuando corresponde.</returns>
    public Task<RbacConsultaPagina> ConsultarProyeccionAdministrativaRbacAsync(RbacAdministracionContexto contexto, RbacConsultaCriterios criterios,
        CancellationToken cancellationToken = default) => unidad.EjecutarTrabajoRbacConAutorizacionVigenteAsync(contexto,
            criterios.Tipo == RbacConsultaTipo.Auditoria ? "ADM_RBAC_AUDITORIA_CONSULTAR" : "ADM_RBAC_CONSULTAR", false,
            sesion => ConsultarPaginaAdministrativaRbacConTotalAsync(sesion, criterios), cancellationToken);

    /// <summary>Comprueba existencia después de autorizar y calcula total/filas sin confundir estado inactivo con ausencia.</summary>
    /// <param name="sesion">Sesión autorizada de la unidad.</param>
    /// <param name="criterios">Criterios validados.</param>
    /// <returns>Página y total del mismo snapshot.</returns>
    private static async Task<RbacConsultaPagina> ConsultarPaginaAdministrativaRbacConTotalAsync(RbacSesionRepositorio sesion, RbacConsultaCriterios criterios)
    {
        if (criterios.Tipo is RbacConsultaTipo.Perfil or RbacConsultaTipo.PerfilPermisos or RbacConsultaTipo.PerfilUsuarios or RbacConsultaTipo.PerfilCatalogoPermisos)
            await ExigirExistenciaRecursoAdministrativoRbacAsync(sesion, "adm_perfil", "id_perfil", "BINARY codigo=BINARY @identidad", criterios.PerfilCodigo!).ConfigureAwait(false);
        if (criterios.Tipo is RbacConsultaTipo.UsuarioPerfiles or RbacConsultaTipo.UsuarioEfectivos)
            await ExigirExistenciaRecursoAdministrativoRbacAsync(sesion, "remit_dest_interno", "id_Remit_Dest_Int", "id_Remit_Dest_Int=@identidad", criterios.UsuarioId).ConfigureAwait(false);
        var consulta = ConstruirOpcionesConsultaAdministrativaRbac(criterios);
        var conteo = new QueryOptions {
            TableName = consulta.TableName, Joins = consulta.Joins, RawConditions = consulta.RawConditions,
            RawParameters = new(consulta.RawParameters), RawSelect = criterios.Tipo == RbacConsultaTipo.UsuarioEfectivos
                ? "COUNT(DISTINCT adm_permiso.id_permiso) AS Valor" : "COUNT(*) AS Valor"
        };
        var total = (await sesion.ConsultarFilasRbacEnTransaccionAsync<RbacValorNumerico>(conteo).ConfigureAwait(false)).Single().Valor;
        if (total > int.MaxValue) throw new RbacAdministracionException("RBAC_DEPENDENCIA_NO_DISPONIBLE", "persistencia", "contar_filas");
        var filas = await sesion.ConsultarFilasRbacEnTransaccionAsync<RbacConsultaFila>(consulta).ConfigureAwait(false);
        if (criterios.Tipo == RbacConsultaTipo.UsuarioEfectivos && filas.Length > 0)
        {
            var origenes = await sesion.ConsultarFilasRbacEnTransaccionAsync<RbacConsultaFila>(new QueryOptions {
                TableName = "adm_perfil_permiso", RawSelect = "adm_permiso.id_permiso AS Id,adm_perfil.codigo AS PerfilCodigo,adm_perfil.nombre AS Nombre",
                Joins = [PerfilJoin, PermisoJoin, UsuarioPerfilJoin, UsuarioJoin],
                RawConditions = ["WHERE adm_usuario_perfil.id_Remit_Dest_Int=@usuario AND remit_dest_interno.Estado_Usuario=1 AND adm_usuario_perfil.activo=1 AND adm_perfil.activo=1 AND adm_perfil_permiso.activo=1 AND adm_permiso.activo=1 AND adm_permiso.id_permiso IN @ids"],
                RawParameters = new() { ["usuario"] = criterios.UsuarioId, ["ids"] = filas.Select(f => f.Id).ToArray() }
            }).ConfigureAwait(false);
            foreach (var fila in filas)
            {
                var perfiles = origenes.Where(o => o.Id == fila.Id).GroupBy(o => o.PerfilCodigo, StringComparer.Ordinal)
                    .OrderBy(g => g.Key, StringComparer.Ordinal).ToArray();
                fila.PerfilesOrigen = perfiles.Select(g => g.Key).ToArray();
                fila.PerfilesOrigenDetalle = perfiles.Select(g => new RbacPerfilOrigenModelo { Codigo = g.Key, Nombre = g.First().Nombre }).ToArray();
            }
        }
        return new(filas, checked((int)total));
    }

    /// <summary>Distingue un recurso inexistente de un recurso con estado inactivo, sin leerlo antes de la autorización.</summary>
    /// <param name="sesion">Sesión autorizada.</param>
    /// <param name="tabla">Tabla fija seleccionada por código.</param>
    /// <param name="columna">Clave fija seleccionada por código.</param>
    /// <param name="condicion">Condición fija con valor separado.</param>
    /// <param name="identidad">Código o ID ya validado.</param>
    /// <returns>Finaliza si existe exactamente un recurso; produce 404 si falta.</returns>
    private static async Task ExigirExistenciaRecursoAdministrativoRbacAsync(RbacSesionRepositorio sesion, string tabla, string columna, string condicion, object identidad)
    {
        var filas = await sesion.ConsultarFilasRbacEnTransaccionAsync<RbacValorNumerico>(new QueryOptions {
            TableName = tabla, RawSelect = columna + " AS Valor", RawConditions = ["WHERE " + condicion],
            RawParameters = new() { ["identidad"] = identidad }, Limit = 2
        }).ConfigureAwait(false);
        if (filas.Length == 0) throw new RbacAdministracionException("RBAC_RECURSO_NO_ENCONTRADO", "consulta", "comprobar_recurso");
        if (filas.Length != 1) throw new RbacAdministracionException("RBAC_DEPENDENCIA_NO_DISPONIBLE", "persistencia", "comprobar_recurso");
    }

    /// <summary>Selecciona una consulta cerrada de las rutas administrativas, con filtros parametrizados y orden total estable.</summary>
    /// <param name="c">Criterios ya validados por el caso de uso.</param>
    /// <returns>Opciones internas del engine sin fragmentos SQL del cliente.</returns>
    private static QueryOptions ConstruirOpcionesConsultaAdministrativaRbac(RbacConsultaCriterios c)
    {
        var q = new QueryOptions { Limit = c.PageSize, Offset = checked((c.Page - 1) * c.PageSize) };
        var condiciones = new List<string>();
        string campoActivo, campoBusqueda;
        switch (c.Tipo)
        {
            case RbacConsultaTipo.Perfiles:
            case RbacConsultaTipo.Perfil:
                q.TableName = "adm_perfil"; q.RawSelect = PerfilSelect;
                campoActivo = "adm_perfil.activo"; campoBusqueda = "CONCAT(adm_perfil.codigo,' ',adm_perfil.nombre)";
                q.OrderByFields = [new() { Column = "Codigo" }, new() { Column = "Id" }];
                if (c.Tipo == RbacConsultaTipo.Perfil) { condiciones.Add("BINARY adm_perfil.codigo=BINARY @perfil"); q.RawParameters["perfil"] = c.PerfilCodigo!; }
                break;
            case RbacConsultaTipo.Permisos:
                q.TableName = "adm_permiso"; q.RawSelect = PermisoSelect;
                campoActivo = "adm_permiso.activo"; campoBusqueda = "CONCAT(adm_permiso.codigo,' ',adm_permiso.nombre)";
                q.OrderByFields = [new() { Column = "Codigo" }, new() { Column = "Id" }];
                break;
            case RbacConsultaTipo.PerfilCatalogoPermisos:
                q.TableName = "adm_permiso";
                q.Joins = ["JOIN adm_perfil ON BINARY adm_perfil.codigo=BINARY @perfil",
                    "LEFT JOIN adm_perfil_permiso ON adm_perfil_permiso.id_permiso=adm_permiso.id_permiso AND adm_perfil_permiso.id_perfil=adm_perfil.id_perfil"];
                q.RawSelect = PermisoSelect + ",adm_perfil.codigo AS PerfilCodigo,adm_perfil.activo AS PerfilActivo," +
                    "CASE WHEN adm_perfil_permiso.id_permiso IS NULL THEN 'ausente' WHEN adm_perfil_permiso.activo=1 THEN 'activo' ELSE 'inactivo' END AS EstadoAsignacion," +
                    "adm_perfil_permiso.activo AS RelacionContextualActiva,adm_perfil_permiso.asignado_en AS AsignacionContextualEn,adm_perfil_permiso.asignado_por AS AsignadoPor";
                q.RawParameters["perfil"] = c.PerfilCodigo!;
                campoActivo = "adm_permiso.activo"; campoBusqueda = "CONCAT(adm_permiso.codigo,' ',adm_permiso.nombre)";
                if (c.EstadoAsignacion is not null)
                    condiciones.Add(c.EstadoAsignacion switch {
                        "activo" => "adm_perfil_permiso.activo=1",
                        "inactivo" => "adm_perfil_permiso.activo=0",
                        "ausente" => "adm_perfil_permiso.id_permiso IS NULL",
                        "sin_asignar" => "(adm_perfil_permiso.id_permiso IS NULL OR adm_perfil_permiso.activo=0)",
                        _ => throw new RbacAdministracionException("RBAC_SOLICITUD_INVALIDA", "validacion", "filtrar_asignacion")
                    });
                q.OrderByFields = [new() { Column = "Codigo" }, new() { Column = "Id" }];
                break;
            case RbacConsultaTipo.Usuarios:
                q.TableName = "remit_dest_interno";
                q.RawSelect = "id_Remit_Dest_Int AS UsuarioId,Login_Usuario AS Login,(Estado_Usuario=1) AS UsuarioActivo";
                campoActivo = "(Estado_Usuario=1)"; campoBusqueda = "CONCAT(id_Remit_Dest_Int,' ',Login_Usuario)";
                q.OrderByFields = [new() { Column = "Login" }, new() { Column = "UsuarioId" }];
                break;
            case RbacConsultaTipo.PerfilPermisos:
                q.TableName = "adm_perfil_permiso"; q.Joins = [PerfilJoin, PermisoJoin];
                q.RawSelect = PermisoSelect + ",adm_perfil.codigo AS PerfilCodigo,adm_perfil.activo AS PerfilActivo,adm_perfil_permiso.activo AS RelacionActiva,adm_perfil_permiso.asignado_en AS AsignadoEn,adm_perfil_permiso.asignado_por AS AsignadoPor";
                campoActivo = "adm_permiso.activo"; campoBusqueda = "CONCAT(adm_permiso.codigo,' ',adm_permiso.nombre)";
                condiciones.Add("BINARY adm_perfil.codigo=BINARY @perfil"); q.RawParameters["perfil"] = c.PerfilCodigo!;
                if (c.RelacionActiva.HasValue) { condiciones.Add("adm_perfil_permiso.activo=@relacion"); q.RawParameters["relacion"] = c.RelacionActiva.Value; }
                q.OrderByFields = [new() { Column = "Codigo" }, new() { Column = "Id" }];
                break;
            case RbacConsultaTipo.PerfilUsuarios:
            case RbacConsultaTipo.UsuarioPerfiles:
                q.TableName = "adm_perfil"; q.Joins = [UsuarioPerfilJoin, UsuarioJoin];
                q.RawSelect = PerfilSelect + "," + RelacionUsuarioSelect + ",remit_dest_interno.Login_Usuario AS Login,adm_perfil.codigo AS PerfilCodigo,adm_perfil.activo AS PerfilActivo";
                if (c.Tipo == RbacConsultaTipo.PerfilUsuarios)
                    q.RawSelect += ",(SELECT COUNT(*) FROM adm_usuario_perfil otro JOIN adm_perfil op ON op.id_perfil=otro.id_perfil WHERE otro.id_Remit_Dest_Int=adm_usuario_perfil.id_Remit_Dest_Int AND otro.activo=1 AND op.activo=1 AND otro.id_perfil<>adm_perfil.id_perfil) AS OtrosPerfilesActivos";
                campoActivo = c.Tipo == RbacConsultaTipo.PerfilUsuarios ? "(remit_dest_interno.Estado_Usuario=1)" : "adm_perfil.activo";
                campoBusqueda = c.Tipo == RbacConsultaTipo.PerfilUsuarios ? "remit_dest_interno.Login_Usuario" : "CONCAT(adm_perfil.codigo,' ',adm_perfil.nombre)";
                condiciones.Add(c.Tipo == RbacConsultaTipo.PerfilUsuarios ? "BINARY adm_perfil.codigo=BINARY @perfil" : "adm_usuario_perfil.id_Remit_Dest_Int=@usuario");
                q.RawParameters[c.Tipo == RbacConsultaTipo.PerfilUsuarios ? "perfil" : "usuario"] = c.Tipo == RbacConsultaTipo.PerfilUsuarios ? c.PerfilCodigo! : c.UsuarioId;
                if(c.Tipo==RbacConsultaTipo.UsuarioPerfiles && c.PerfilCodigo is not null) { condiciones.Add("BINARY adm_perfil.codigo=BINARY @perfilExacto"); q.RawParameters["perfilExacto"]=c.PerfilCodigo; }
                if (c.RelacionActiva.HasValue) { condiciones.Add("adm_usuario_perfil.activo=@relacion"); q.RawParameters["relacion"] = c.RelacionActiva.Value; }
                q.OrderByFields = c.Tipo == RbacConsultaTipo.PerfilUsuarios
                    ? [new() { Column = "Login" }, new() { Column = "UsuarioId" }] : [new() { Column = "Codigo" }, new() { Column = "Id" }];
                break;
            case RbacConsultaTipo.UsuarioEfectivos:
                q.TableName = "adm_perfil_permiso"; q.Joins = [PerfilJoin, PermisoJoin, UsuarioPerfilJoin, UsuarioJoin];
                q.RawSelect = "DISTINCT " + PermisoSelect;
                condiciones.Add("adm_usuario_perfil.id_Remit_Dest_Int=@usuario AND remit_dest_interno.Estado_Usuario=1 AND adm_usuario_perfil.activo=1 AND adm_perfil.activo=1 AND adm_perfil_permiso.activo=1 AND adm_permiso.activo=1 AND BINARY LEFT(adm_permiso.codigo,4)=BINARY 'ADM_'");
                q.RawParameters["usuario"] = c.UsuarioId;
                campoActivo = "adm_permiso.activo"; campoBusqueda = "CONCAT(adm_permiso.codigo,' ',adm_permiso.nombre)";
                q.OrderByFields = [new() { Column = "Codigo" }, new() { Column = "Id" }];
                break;
            case RbacConsultaTipo.Auditoria:
                q.TableName = "adm_rbac_eventos_consulta";
                q.RawSelect = "origen AS Origen,id_evento AS EventoId,familia AS Familia,operacion AS Operacion,perfil_codigo AS PerfilCodigo,permiso_codigo AS PermisoCodigo,id_destinatario AS DestinatarioId,id_actor AS ActorId,estado_anterior AS EstadoAnterior,estado_actual AS EstadoActual,cambio_aplicado AS CambioAplicado,fecha_utc AS FechaUtc,request_id AS CorrelacionEvento";
                campoActivo = "cambio_aplicado"; campoBusqueda = "perfil_codigo";
                q.OrderByFields = [new() { Column = "FechaUtc", Direction = "DESC" }, new() { Column = "Origen" }, new() { Column = "EventoId", Direction = "DESC" }];
                if (c.Origen is not null) { condiciones.Add("origen=@origen"); q.RawParameters["origen"] = c.Origen; }
                if (c.Familia is not null) { condiciones.Add("familia=@familia"); q.RawParameters["familia"] = c.Familia; }
                if (c.PerfilCodigo is not null) { condiciones.Add("BINARY perfil_codigo=BINARY @perfil"); q.RawParameters["perfil"] = c.PerfilCodigo; }
                if (c.ActorId.HasValue) { condiciones.Add("id_actor=@actor"); q.RawParameters["actor"] = c.ActorId.Value; }
                if (c.DestinatarioId.HasValue) { condiciones.Add("id_destinatario=@destinatario"); q.RawParameters["destinatario"] = c.DestinatarioId.Value; }
                if (c.DesdeUtc.HasValue) { condiciones.Add("fecha_utc>=@desde"); q.RawParameters["desde"] = c.DesdeUtc.Value; }
                if (c.HastaUtc.HasValue) { condiciones.Add("fecha_utc<@hasta"); q.RawParameters["hasta"] = c.HastaUtc.Value; }
                break;
            default: throw new RbacAdministracionException("RBAC_SOLICITUD_INVALIDA", "validacion", "seleccionar_consulta");
        }
        if (c.Activo.HasValue) { condiciones.Add(campoActivo + "=@activo"); q.RawParameters["activo"] = c.Activo.Value; }
        if (!string.IsNullOrWhiteSpace(c.Buscar)) { condiciones.Add("LOCATE(@buscar," + campoBusqueda + ")>0"); q.RawParameters["buscar"] = c.Buscar; }
        if (c.Modulo is not null && c.Tipo is RbacConsultaTipo.Permisos or RbacConsultaTipo.PerfilPermisos or RbacConsultaTipo.UsuarioEfectivos or RbacConsultaTipo.PerfilCatalogoPermisos)
        { condiciones.Add("BINARY adm_permiso.modulo=BINARY @modulo"); q.RawParameters["modulo"] = c.Modulo; }
        q.RawConditions = condiciones.Count == 0 ? [] : ["WHERE " + string.Join(" AND ", condiciones)];
        return q;
    }
}
