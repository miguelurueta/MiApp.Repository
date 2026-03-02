using DocuArchiCore.Abstractions.Security;
using MiApp.DTOs.DTOs.Errors;
using MiApp.DTOs.DTOs.Utilidades;
using MiApp.Models.Models.GestorDocumental.usuario;
using MiApp.Repository.DataAccess;
using MiApp.Repository.ErrorController;
using System;
using System;
using System.Collections.Generic;
using System.Collections.Generic;
using System.Linq;
using System.Net.Http;
using System.Text;
using System.Threading.Tasks;
using System.Threading.Tasks;
using System.Web;
namespace MiApp.Repository.Repositorio.GestorDocumental.usuario
{
    public interface IRemitDestInternoPerfilProduccionR
    {
        Task<ErrorController.AppResponse<object>> AsignaPermisosPerfilUsuarioGestion(int idUsuarioGestion, string defaultDbAlias);
        Task<DTOs.DTOs.Utilidades.AppResponses<RemitDestInternoPerfilProduccion>> SolicitaRemitDestInternoPerfilProduccion(int idUsuarioGestion,string defaultDbAlias);
    }

    public class RemitDestInternoPerfilProduccionR : IRemitDestInternoPerfilProduccionR
    {
        private readonly IDapperCrudEngine _DaperCrudEngine;
        private readonly ISesionGestionDocumental _sesion;

        public RemitDestInternoPerfilProduccionR(
            IDapperCrudEngine daperCrudEngine,
            ISesionGestionDocumental sesion)
        {
            _DaperCrudEngine = daperCrudEngine;
            _sesion = sesion;
        }
        public async Task<AppResponses<RemitDestInternoPerfilProduccion>>SolicitaRemitDestInternoPerfilProduccion(int idUsuarioGestion,
            string defaultDbAlias)
        {
            try
            {
                var queryOptionsEmp = new QueryOptions
                {
                    TableName = "remit_dest_interno_perfil_produccion",
                    Filters = new Dictionary<string, object>
            {
                { "remit_dest_interno_idremit_dest_interno", idUsuarioGestion }
            },
                    OrderByFields = new List<OrderByField>
            {
                new OrderByField { Column = "id_perfil_produccion", Direction = "DESC" }
            },
                    Limit = 1,
                    DefaultAlias = defaultDbAlias
                };

                var resultadoD = await _DaperCrudEngine
                    .GetAllAsync<RemitDestInternoPerfilProduccion>(queryOptionsEmp);

                if (!resultadoD.Success || resultadoD.Data == null || !resultadoD.Data.Any())
                {
                    return new DTOs.DTOs.Utilidades.AppResponses<RemitDestInternoPerfilProduccion>
                    {
                        success = false,
                        message = $"No existe un perfil de gestión para el usuario {idUsuarioGestion}.",
                        errors = new[] {
                            new AppError
                            {
                                Message = $"No existe un perfil de gestión para el usuario {idUsuarioGestion}.",
                                Type = "Login",
                                Field = "RemitDestInternoPerfilProduccionR.SolicitaRemitDestInternoPerfilProduccion"
                            }
                        },
                        data = null
                    };
                }
                var perfil = resultadoD.Data.First();
                return new DTOs.DTOs.Utilidades.AppResponses<RemitDestInternoPerfilProduccion>
                {
                    success = true,
                    message = "PERFIL_REMITIDO",
                    data = perfil
                };
            }
            catch (Exception ex) {
                return new DTOs.DTOs.Utilidades.AppResponses<RemitDestInternoPerfilProduccion>
                {
                    success = false,
                    message = "Error al solicitar perfil de gestión.",
                    errors = new[] { new AppError {
                           Message = ex.Message,
                           Type = "Exception",
                           Field = "RemitDestInternoPerfilProduccionR.SolicitaRemitDestInternoPerfilProduccion"
                       } },
                    data = null
                };
            }
        }
        public async Task<ErrorController.AppResponse<object>> AsignaPermisosPerfilUsuarioGestion(
     int idUsuarioGestion,
     string defaultDbAlias)
        {
            try
            {
                var queryOptionsEmp = new QueryOptions
                {
                    TableName = "remit_dest_interno_perfil_produccion",
                    Filters = new Dictionary<string, object>
            {
                { "remit_dest_interno_idremit_dest_interno", idUsuarioGestion }
            },
                    OrderByFields = new List<OrderByField>
            {
                new OrderByField { Column = "id_perfil_produccion", Direction = "DESC" }
            },
                    Limit = 1,
                    DefaultAlias = defaultDbAlias
                };

                var resultadoD = await _DaperCrudEngine
                    .GetAllAsync<RemitDestInternoPerfilProduccion>(queryOptionsEmp);

                if (!resultadoD.Success || resultadoD.Data == null || !resultadoD.Data.Any())
                {
                    return new ErrorController.AppResponse<object>
                    {
                        Success = false,
                        Message = $"No existe un perfil de gestión para el usuario {idUsuarioGestion}.",
                        ErrorMessage = "NOT_FOUND",
                        Data = null
                    };
                }

                var perfil = resultadoD.Data.First();

                // ============================================================
                // 🔥 1. ASIGNAR VARIABLES DIRECTAS
                // ============================================================

                _sesion.GA_IDUSUARIOGESTION = idUsuarioGestion;

                // ============================================================
                // 🔥 2. MAPEO MANUAL 1:1 ENTRE PERFIL → SESION (GESTIÓN DOCUMENTAL)
                // ============================================================

                _sesion.GA_Manager_Produccion = perfil.Manager_Produccion;
                _sesion.GA_Generar_Documento = perfil.Generar_Documento;
                _sesion.GA_Anular_documento = perfil.Anular_documento;
                _sesion.GA_Eliminar_documento = perfil.Eliminar_documento;
                //_sesion.GA_= perfil.Almacenar_Documento;
                _sesion.GA_Radicar_enviar_documento = perfil.Radicar_enviar_documento;

                _sesion.GA_MANAGER_CONFIGURACION = perfil.MANAGER_CONFIGURACION;
                _sesion.GA_MANAGER_GESTION = perfil.MANAGER_GESTION;

                // -------- Unidad de Conservación --------
                _sesion.GA_REGISTRA_UNIDAD_CONSERVACION = perfil.REGISTRA_UNIDAD_CONSERVACION;
                _sesion.GA_EDITA_UNIDAD_CONSERVACION = perfil.EDITA_UNIDAD_CONSERVACION;
                _sesion.GA_ELIMINA_UNIDAD_CONSERVACION = perfil.ELIMINA_UNIDAD_CONSERVACION;
                _sesion.GA_ARCHIVA_UNIDAD_CONSERVACION = perfil.ARCHIVA_UNIDAD_CONSERVACION;
                _sesion.GA_APLICATRD_UNIDAD_CONSERVACION = perfil.APLICATRD_UNIDAD_CONSERVACION;
                _sesion.GA_TRANSLADO_UNIDAD_CONSERVACION = perfil.TRANSLADO_UNIDAD_CONSERVACION;

                // -------- Expedientes --------
                _sesion.GESTION_EXPEDIENTE = perfil.GESTION_EXPEDIENTE;
                _sesion.GA_REGISTRA_EXPEDIENTES = perfil.REGISTRA_EXPEDIENTES;
                _sesion.GA_EDITA_EXPEDIENTES = perfil.EDITA_EXPEDIENTES;
                _sesion.GA_ELIMINA_EXPEDIENTES = perfil.ELIMINA_EXPEDIENTES;
                _sesion.GA_ARCHIVA_EXPEDIENTES = perfil.ARCHIVA_EXPEDIENTES;
                _sesion.GA_APLICATRD_EXPEDIENTES = perfil.APLICATRD_EXPEDIENTES;
                _sesion.GA_TRANSLADO_EXPEDIENTES = perfil.TRANSLADO_EXPEDIENTES;

                // -------- Documentos --------
                _sesion.GA_REGISTRA_DOCUMENTOS = perfil.REGISTRA_DOCUMENTOS;
                _sesion.GA_EDITA_DOCUMENTOS = perfil.EDITA_DOCUMENTOS;
                _sesion.GA_ELIMINA_DOCUMENTOS = perfil.ELIMINA_DOCUMENTOS;
                _sesion.GA_ARCHIVA_DOCUMENTOS = perfil.ARCHIVA_DOCUMENTOS;
                _sesion.GA_APLICATRD_DOCUMENTOS = perfil.APLICATRD_DOCUMENTOS;
                _sesion.GA_TRANSLADO_DOCUMENTOS = perfil.TRANSLADO_DOCUMENTOS;
                _sesion.GA_ALMACENAR_DOCUMENTO = 1;
                // -------- Otros permisos --------
                _sesion.GA_PRESTAMO_ARCHIVO = perfil.PRESTAMO_ARCHIVO;
                _sesion.GA_CLASIFICA_DOCUMENTOS = perfil.CLASIFICA_DOCUMENTOS;
                _sesion.GA_ASIGNA_UNIDAD_CONSERVACION_DOCUMENTOS = perfil.ASIGNA_UNIDAD_CONSERVACION_DOCUMENTOS;
                _sesion.GA_ASIGNA_EXPEDIENTE_DOCUMENTOS = perfil.ASIGNA_EXPEDIENTE_DOCUMENTOS;
                _sesion.GA_SELECCIONA_CLASE_DOCUMENTOS = perfil.SELECCIONA_CLASE_DOCUMENTOS;
                _sesion.GA_CLASIFICA_UNIDAD_CONSERVACION = perfil.CLASIFICA_UNIDAD_CONSERVACION;
                _sesion.GA_CLASIFICA_EXPEDIENTES = perfil.CLASIFICA_EXPEDIENTES;

                // -------- Administración --------
                _sesion.GA_ADMINISTRACION_ORGANICA = perfil.ADMINISTRACION_ORGANICA;
                _sesion.GA_ADMINISTRACION_ESTRUCTURA_ARCHIVO = perfil.ADMINISTRACION_ESTRUCTURA_ARCHIVO;
                _sesion.GA_ADMINISTRACION_TRD = perfil.ADMINISTRACION_TRD;
                _sesion.GA_ADMINISTRACION_TVD = perfil.ADMINISTRACION_TVD;
                _sesion.GA_ADMINISTRACION_CCD = perfil.ADMINISTRACION_CCD;
                _sesion.GA_ADMINISTRACION_INSTRUMENTO = perfil.ADMINISTRACION_INSTRUMENTO;
                _sesion.GA_OPCIONGESTION = 1;
                // -------- Producción --------
                _sesion.PRODUCCION_MANAGER = perfil.PRODUCCION_MANAGER;
                _sesion.GESTION_FISICA = perfil.GESTION_FISICA;
                _sesion.GESTION_UNIDAD_CONSERVACION = perfil.GESTION_UNIDAD_CONSERVACION;
                _sesion.CONSULTA_EXPEDIENTE = perfil.CONSULTA_EXPEDIENTE;
                _sesion.GA_CONSULTA_CUADRO_CLASIFICACION= perfil.CONSULTA_CUADRO_CLASIFICACION;
                _sesion.GA_CONSULTA_TABLA_RETENCION = perfil.CONSULTA_TABLA_RETENCION;
                // -------- Firmas --------
                _sesion.FIRMA_DIGITAL_DOCUMENTO_GD = perfil.FIRMA_DIGITAL_DOCUMENTO_GD;
                _sesion.Radicar_enviar_documento_master_interno = perfil.Radicar_enviar_documento_master_interno;

                // -------- Visor Express --------
                _sesion.UTIL_VISOR_EXPRESS_PRODUCION = perfil.UTIL_VISOR_EXPRESS_PRODUCION;
                _sesion.UTIL_VISOR_EXPRESS_APROBACION = perfil.UTIL_VISOR_EXPRESS_APROBACION;
                _sesion.UTIL_VISOR_EXPRESS_EXPEDIENTE = perfil.UTIL_VISOR_EXPRESS_EXPEDIENTE;
                _sesion.UTIL_VISOR_EXPRESS_CONSULTAS = perfil.UTIL_VISOR_EXPRESS_CONSULTAS;
                _sesion.UTIL_VISOR_EXPRESS_DOCUARCHI = perfil.UTIL_VISOR_EXPRESS_DOCUARCHI;

                // -------- Migración --------
                _sesion.UTIL_MODULO_CONSULTA_MIGRA_FORMATO_ARCHIVO = perfil.UTIL_MODULO_CONSULTA_MIGRA_FORMATO_ARCHIVO;
                _sesion.UTIL_MODULO_MIGRA_FORMATO_ARCHIVO = perfil.UTIL_MODULO_MIGRA_FORMATO_ARCHIVO;
                _sesion.UTIL_MIGRA_FORMATO_ARCHIVO = perfil.UTIL_MIGRA_FORMATO_ARCHIVO;
                _sesion.UTIL_MIGRA_LOAD_FORMATO_ARCHIVO = perfil.UTIL_MIGRA_LOAD_FORMATO_ARCHIVO;
                _sesion.UTIL_MIGRA_REMPLAZA_VERSION_DOCUMENTO = perfil.UTIL_MIGRA_REMPLAZA_VERSION_DOCUMENTO;

                // -------- Correspondencia --------
                _sesion.UTILGCOROptionHCarchivaTramite = perfil.UTILGCOROptionHCarchivaTramite;

                return new ErrorController.AppResponse<object>
                {
                    Success = true,
                    Message = "PERMISOS_ASIGNADOS",
                    Data = null,
                    Meta = AppMetaBuilder.Build(resultadoD, 1, 1,
                        "RemitDestInternoPerfilProduccionR.AsignaPermisosPerfilUsuarioGestion", "")
                };
            }
            catch (Exception ex)
            {
                return new ErrorController.AppResponse<object>
                {
                    Success = false,
                    Message = "Error al asignar permisos de perfil.",
                    ErrorMessage = ex.Message,
                    Data = null
                };
            }
        }

    }


}
