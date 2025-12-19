using DocuArchiCore.Abstractions.Security;
using MiApp.Models.Models.Radicacion.Usuario;
using MiApp.Repository.DataAccess;
using MiApp.Repository.ErrorController;
using MySqlX.XDevAPI;

namespace MiApp.Repository.Repositorio.Radicador.Usuario
{
    public interface IPerfilarUsuarioRadicadorR
    {
        Task<AppResponse<object>> SolicitaPerfilUsuarioRadicador(
            int idUsuarioRadicador,
            string defaultDbAlias);
    }

    public class PerfilarUsuarioRadicadorR : IPerfilarUsuarioRadicadorR
    {
        private readonly IDapperCrudEngine _daperCrudEngine;
        private readonly ISesionRadicacion _sesion;
        public PerfilarUsuarioRadicadorR(IDapperCrudEngine daperCrudEngine, ISesionRadicacion sesion)
        {
            _daperCrudEngine = daperCrudEngine;
            _sesion = sesion;
        }
        public async Task<AppResponse<object>> SolicitaPerfilUsuarioRadicador(
            int idUsuarioRadicador,
            string defaultDbAlias)
        {
            QueryResult<PerfilarUsuarioRadicador>? resultadoD = null;

            try
            {
                var queryOptions = new QueryOptions
                {
                    TableName = "perfilar_usuario_radicador",
                    Filters = new Dictionary<string, object>
                    {
                        { "Usuario_Radicador_id_usuario", idUsuarioRadicador }
                    },
                    OrderByFields = new List<OrderByField>
                    {
                        new OrderByField
                        {
                            Column = "Usuario_Radicador_id_usuario",
                            Direction = "DESC"
                        }
                    },
                    Limit = 1,
                    DefaultAlias = defaultDbAlias
                };

                resultadoD = await _daperCrudEngine.GetAllAsync<PerfilarUsuarioRadicador>(queryOptions);

                Dictionary<string, object> propiedades = new();

                PerfilarUsuarioRadicador? perfil = null;

                if (resultadoD.Success &&
                    resultadoD.Data != null &&
                    resultadoD.Data.Any())
                {
                    perfil = resultadoD.Data.First();

                    // ============================================================
                    // 🔥 1. MAPEAR PERFIL → SESION (RADICACIÓN)
                    // ============================================================

                    _sesion.RA_PERMISO_RADICADO = perfil.Permiso_Radicado;
                    _sesion.RA_PERMISO_ADICIONAR_DEST_INTERNO = perfil.Permiso_Adicionar_Dest_Interno;
                    _sesion.RA_PERMISO_CONSULTA = perfil.Permiso_Consulta;
                    _sesion.RA_PERMISO_EDITA_RADICADO = perfil.Permiso_Eidta_Radicado;
                    _sesion.RA_PERMISO_ELIMINA_RADICADO = perfil.Permiso_Elimina_Radicado;
                    _sesion.RA_PERMISO_GENERAR_GUIA = perfil.Permiso_Generar_Guia;
                    _sesion.RA_PERMISO_IMPRIMIR_GUIA = perfil.Permiso_Imprimir_Guia;
                    _sesion.RA_PERMISO_ELIMINAR_GUIA = perfil.Permiso_Eliminar_Guia;
                    _sesion.RA_PERMISO_EDITAR_GUIA = perfil.Permiso_Editar_Guia;

                    _sesion.RA_PERMISO_GESTION_RESPUESTA = perfil.Permiso_Gestion_Respuesta;
                    _sesion.RA_PERMISO_GESTION_CORRESPONDENCIA = perfil.Permiso_Gestion_Correspondencia;
                    _sesion.RA_PERMISO_GESTION_REPORTES = perfil.Permiso_Gestion_Reportes;

                    _sesion.RA_PERMISO_REMISION_CORRESPONDENCIA_INTERNA = perfil.Permiso_remision_correspondencia_interna;
                    _sesion.RA_PERMISO_GESTION_CORRESPONDENCIA_SIMPLE = perfil.Permiso_Gestion_Correspondencia_Simple;

                    _sesion.RA_PERMISO_HISTORIAL_CORRESPONDENCIA = perfil.PermisoHistorialCorrespodencia;
                    _sesion.RA_PERMISO_CORRESPONDENCIA_ARCHIVA = perfil.PermisoCorrespodenciaArchiva;
                    _sesion.RA_PERMISO_CORRESPONDENCIA_REVERSA = perfil.PermisoCorrespodenciaReversa;
                    _sesion.RA_PERMISO_CORRESPONDENCIA_REASIGNAR = perfil.PermisoCorrespodenciaReasignar;

                    _sesion.RA_PERMISO_CONTROL_CORRESP_REVERSA = perfil.PermisoControlCorrespodenciaReversa;
                    _sesion.RA_PERMISO_CONTROL_CORRESP_REASIGNA = perfil.PermisoControlCorrespodenciaReasigna;
                    _sesion.RA_PERMISO_CONTROL_CORRESP = perfil.PermisoControlCorrespodencia;
                    _sesion.RA_PERMISO_CONTROL_CORRESP_ARCHIVA = perfil.PermisoControlCorrespodenciaArchiva;

                    _sesion.RA_PERMISO_RADICACION_INTERNA = perfil.PermisoRadicacionInterna;
                    _sesion.RA_PERMISO_RADICACION_INTERNA_NOMBRE_TERCERO = perfil.PermisoRadicacionInternaAnombreTercero;
                    _sesion.RA_PERMISO_RADICACION_INTERNA_ADD_TERCERO = perfil.PermisoRadicacionInternaAddTercero;
                    _sesion.RA_PERMISO_RADICACION_INTERNA_EDIT_TERCERO = perfil.PermisoRadicacionInternaEDTercero;
                    _sesion.RA_PERMISO_RADICACION_INTERNA_DEL_TERCERO = perfil.PermisoRadicacionInternaDelTercero;
                    _sesion.RA_PERMISO_RADICACION_INTERNA_EDITA_RADICADO = perfil.PermisoRadicacionInternaEditaRadicado;
                    _sesion.RA_PERMISO_RADICACION_INTERNA_EDITA_TIPO_TRAMITE = perfil.PermisoRadicacionInternaEditaRsdicadoTipoTramite;
                    _sesion.RA_PERMISO_RADICACION_INTERNA_EDITA_DOC_RADICADO = perfil.PermisoRadicacionInternaEditaDocumetoRadicado;
                    _sesion.RA_PERMISO_RADICACION_INTERNA_CONSULTA = perfil.PermisoRadicacionInternaConsulta;
                    _sesion.RA_PERMISO_IMPRIME_RADICADO= perfil.RaPermisoIprimeRadicado;
    }
                else
                {
                    // Usuario sin perfil → permisos en 0
                    propiedades = new Dictionary<string, object>();
                }

                return new AppResponse<object>
                {
                    Success = true,
                    Message = "YES",
                    ErrorMessage = "",
                    Data = propiedades,
                    Meta = AppMetaBuilder.Build(resultadoD, 1, 1, "SolicitaPerfilUsuarioRadicador", "")
                };
            }
            catch (Exception ex)
            {
                return new AppResponse<object>
                {
                    Success = false,
                    Message = "Error consultando perfil de usuario radicador: " + ex.Message,
                    ErrorMessage = ex.Message,
                    Data = null
                };
            }
        }
    }
    /// <summary>
    /// Consulta los permisos del usuario radicador.
    /// Fecha: 2025-10-22
    /// Autor: Miguel Angel Urueta Miranda
    /// </summary>
    //public async Task<AppResponse<object>> SolicitaPerfilUsuarioRadicador(
    //    int idUsuarioRadicador,
    //    string defaultDbAlias)
    //{
    //    try
    //    {
    //        var queryOptions = new QueryOptions
    //        {
    //            TableName = "perfilar_usuario_radicador",
    //            Filters = new Dictionary<string, object>
    //            {
    //                { "Usuario_Radicador_id_usuario", idUsuarioRadicador }
    //            },
    //            OrderByFields = new List<OrderByField>
    //            {
    //                new OrderByField
    //                {
    //                    Column = "Usuario_Radicador_id_usuario",
    //                    Direction = "DESC"
    //                }
    //            },
    //            Limit = 1,
    //            DefaultAlias = defaultDbAlias
    //        };

    //        // 🔥 Ejecutar consulta Dapper
    //        var resultadoD = await _daperCrudEngine.GetAllAsync<PerfilarUsuarioRadicador>(queryOptions);

    //        Dictionary<string, object> propiedades;

    //        if (resultadoD.Success &&
    //            resultadoD.Data != null &&
    //            resultadoD.Data.Any())
    //        {
    //            var perfil = resultadoD.Data.First();

    //            // Construir diccionario con los permisos
    //            propiedades = new Dictionary<string, object>
    //            {
    //                { "RA_PERMISO_RADICADO", perfil.Permiso_Radicado },
    //                { "RA_PERMISO_ADICIONAR_DEST_INTERNO", perfil.Permiso_Adicionar_Dest_Interno },
    //                { "RA_PERMISO_CONSULTA", perfil.Permiso_Consulta },
    //                { "RA_PERMISO_EDITA_RADICADO", perfil.Permiso_Eidta_Radicado },
    //                { "RA_PERMISO_ELIMINA_RADICADO", perfil.Permiso_Elimina_Radicado },
    //                { "RA_PERMISO_GENERAR_GUIA", perfil.Permiso_Generar_Guia },
    //                { "RA_PERMISO_IMPRIMIR_GUIA", perfil.Permiso_Imprimir_Guia },
    //                { "RA_PERMISO_ELIMINAR_GUIA", perfil.Permiso_Eliminar_Guia },
    //                { "RA_PERMISO_EDITAR_GUIA", perfil.Permiso_Editar_Guia },
    //                { "RA_PERMISO_GESTION_RESPUESTA", perfil.Permiso_Gestion_Respuesta },
    //                { "RA_PERMISO_GESTION_CORRESPONDENCIA", perfil.Permiso_Gestion_Correspondencia },
    //                { "RA_PERMISO_GESTION_REPORTES", perfil.Permiso_Gestion_Reportes },
    //                { "RA_PERMISO_REMISION_CORRESPONDENCIA_INTERNA", perfil.Permiso_remision_correspondencia_interna },
    //                { "RA_PERMISO_GESTION_CORRESPONDENCIA_SIMPLE", perfil.Permiso_Gestion_Correspondencia_Simple },
    //                { "RA_PERMISO_HISTORIAL_CORRESPONDENCIA", perfil.PermisoHistorialCorrespodencia },
    //                { "RA_PERMISO_CORRESPONDENCIA_ARCHIVA", perfil.PermisoCorrespodenciaArchiva },
    //                { "RA_PERMISO_CORRESPONDENCIA_REVERSA", perfil.PermisoCorrespodenciaReversa },
    //                { "RA_PERMISO_CORRESPONDENCIA_REASIGNAR", perfil.PermisoCorrespodenciaReasignar },
    //                { "RA_PERMISO_CONTROL_CORRESP_REVERSA", perfil.PermisoControlCorrespodenciaReversa },
    //                { "RA_PERMISO_CONTROL_CORRESP_REASIGNA", perfil.PermisoControlCorrespodenciaReasigna },
    //                { "RA_PERMISO_CONTROL_CORRESP", perfil.PermisoControlCorrespodencia },
    //                { "RA_PERMISO_CONTROL_CORRESP_ARCHIVA", perfil.PermisoControlCorrespodenciaArchiva },
    //                { "RA_PERMISO_RADICACION_INTERNA", perfil.PermisoRadicacionInterna },
    //                { "RA_PERMISO_RADICACION_INTERNA_NOMBRE_TERCERO", perfil.PermisoRadicacionInternaAnombreTercero },
    //                { "RA_PERMISO_RADICACION_INTERNA_ADD_TERCERO", perfil.PermisoRadicacionInternaAddTercero },
    //                { "RA_PERMISO_RADICACION_INTERNA_EDIT_TERCERO", perfil.PermisoRadicacionInternaEDTercero },
    //                { "RA_PERMISO_RADICACION_INTERNA_DEL_TERCERO", perfil.PermisoRadicacionInternaDelTercero },
    //                { "RA_PERMISO_RADICACION_INTERNA_EDITA_RADICADO", perfil.PermisoRadicacionInternaEditaRadicado },
    //                { "RA_PERMISO_RADICACION_INTERNA_EDITA_TIPO_TRAMITE", perfil.PermisoRadicacionInternaEditaRsdicadoTipoTramite },
    //                { "RA_PERMISO_RADICACION_INTERNA_EDITA_DOC_RADICADO", perfil.PermisoRadicacionInternaEditaDocumetoRadicado },
    //                { "RA_PERMISO_RADICACION_INTERNA_CONSULTA", perfil.PermisoRadicacionInternaConsulta }
    //            };
    //        }
    //        else
    //        {
    //            // SIN PERFIL → Permisos en 0
    //            propiedades = typeof(PerfilarUsuarioRadicador)
    //                .GetProperties()
    //                .Where(p => p.Name != "Usuario_Radicador_id_usuario")
    //                .ToDictionary(
    //                    prop => "RA_" + prop.Name.ToUpper(),
    //                    prop => (object)0
    //                );
    //        }

    //        return new AppResponse<object>
    //        {
    //            Success = true,
    //            Message = "YES",
    //            ErrorMessage = "",
    //            Data = propiedades,
    //            Meta = AppMetaBuilder.Build(resultadoD, 1, 1, "PerfilarUsuarioRadicadorR.SolicitaPerfilUsuarioRadicador", "")
    //        };
    //    }
    //    catch (Exception ex)
    //    {
    //        return new AppResponse<object>
    //        {
    //            Success = false,
    //            Message = "Error consultando perfil de usuario radicador: " + ex.Message,
    //            ErrorMessage = ex.Message,
    //            Data = null
    //        };
    //    }
    //}
}


