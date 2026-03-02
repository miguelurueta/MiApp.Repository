using DocuArchiCore.Abstractions.Security;
using MiApp.Models.Models.Workflow.Usuario;
using MiApp.Repository.DataAccess;
using MiApp.Repository.ErrorController;
using MiApp.Repository.Repositorio.DataAccess;
using MySqlX.XDevAPI;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace MiApp.Repository.Repositorio.Workflow.usuario
{
    public interface IPermisosUsuarioWorkflowR {
        Task<AppResponse<object>> AsignaPermisosPerfilUsuarioWorkflow(
    int idUsuarioWorkflow,
    string defaultDbAlias);
        Task<AppResponse<PermisosUsuarioWorkflow>> SolicitaPermisosPerfilUsuarioWorkflow(int idUsuarioWorkflow,
    string defaultDbAlias);
    }
    public class PermisosUsuarioWorkflowR: IPermisosUsuarioWorkflowR 
    {
        private readonly IDapperCrudEngine _DaperCrudEngine;
        private readonly ISesionWorkflow _sesion;
        public PermisosUsuarioWorkflowR(IDapperCrudEngine daperCrudEngine, ISesionWorkflow sesion)
        {
            _DaperCrudEngine = daperCrudEngine;
            _sesion = sesion;
        }
        public async Task<AppResponse<PermisosUsuarioWorkflow>> SolicitaPermisosPerfilUsuarioWorkflow(int idUsuarioWorkflow,
    string defaultDbAlias) { 
            try
            {
                var queryOptions = new QueryOptions
                {
                    TableName = "permisos_usuario_workflow",
                    Filters = new Dictionary<string, object>
            {
                { "Usuario_Workflow_idU_suario", idUsuarioWorkflow }
            },
                    OrderByFields = new List<OrderByField>
            {
                new OrderByField { Column = "Usuario_Workflow_idU_suario", Direction = "DESC" }
            },
                    Limit = 1,
                    DefaultAlias = defaultDbAlias
                };
                var resultadoD = await _DaperCrudEngine.GetAllAsync<PermisosUsuarioWorkflow>(queryOptions);
                return new AppResponse<PermisosUsuarioWorkflow>
                {
                    Success = resultadoD.Success,
                    Message = resultadoD.Message,
                    Data = resultadoD.Data?.FirstOrDefault(),
                    Meta = AppMetaBuilder.Build(
                        resultadoD, 1, 1,
                        "PermisosUsuarioWorkflowR.SolicitaPermisosPerfilUsuarioWorkflow", "")
                };
            }
            catch (Exception ex)
            {
                return new AppResponse<PermisosUsuarioWorkflow>
                {
                    Success = false,
                    Message = "Error al solicitar permisos de perfil workflow.",
                    ErrorMessage = ex.Message,
                    Data = null
                };
            }
        }
        public async Task<AppResponse<object>> AsignaPermisosPerfilUsuarioWorkflow(
    int idUsuarioWorkflow,
    string defaultDbAlias)
        {
            try
            {
                var queryOptions = new QueryOptions
                {
                    TableName = "permisos_usuario_workflow",
                    Filters = new Dictionary<string, object>
            {
                { "Usuario_Workflow_idU_suario", idUsuarioWorkflow }
            },
                    OrderByFields = new List<OrderByField>
            {
                new OrderByField { Column = "Usuario_Workflow_idU_suario", Direction = "DESC" }
            },
                    Limit = 1,
                    DefaultAlias = defaultDbAlias
                };
               
                var resultadoD = await _DaperCrudEngine.GetAllAsync<PermisosUsuarioWorkflow>(queryOptions);

                if (!resultadoD.Success ||resultadoD.Data?.Any() != true)
                {
                    return new AppResponse<object>
                    {
                        Success = false,
                        Message = $"No existe un perfil workflow para el usuario {idUsuarioWorkflow}.",
                        ErrorMessage = "NOT_FOUND",
                        Data = null
                    };
                }

                var perfil = resultadoD.Data.First();

                // ============================================================
                // 🔥 1. ASIGNAR VARIABLES DIRECTAS
                // ============================================================

                _sesion.Id_Usuario_Workflow = idUsuarioWorkflow;

                // ============================================================
                // 🔥 2. MAPEO COMPLETO 1:1 PERFIL → SESION WORKFLOW
                //     (Basado EXACTAMENTE en ISesionWorkflow)
                // ============================================================

                _sesion.Seleccion_Manual = perfil.Seleccion_Manual;
                _sesion.Seleccion_Automatico = perfil.Seleccion_Automatico;
                _sesion.Actualizar_Imagen = perfil.Actualizar_Imagen;
                _sesion.Datos_Externos = perfil.Datos_Externos;
                _sesion.Interactuar_Aplicaciones = perfil.Interactuar_Aplicaciones;
                _sesion.Interactuar_Mensageria = perfil.Interactuar_Mensajeria;
                _sesion.Interactuar_Alertas = perfil.Interactuar_Alertas;
                _sesion.Editar_Indice_Imagen = perfil.Editar_Indice_Imagen;
                _sesion.Cambio_Ruta = perfil.Cambio_Ruta;
                _sesion.Interactuar_Anotaciones = perfil.Interactuar_Anotaciones;
                _sesion.Interactuar_Pendiente = perfil.Interactuar_Pendiente;

                _sesion.CAMBIO_USUARIO = perfil.Cambio_Usuario;
                _sesion.RECUPERAR_TAREA = perfil.Recuperar_Tarea;
                _sesion.UNIR_TAREA = perfil.Unir_Tarea;
                _sesion.DUPLICAR_DOCUMENTO = perfil.Duplicar_documento;

                _sesion.AGREGAR_DOCUMENTO_LIBRE_WF = perfil.Agregar_documento_libre;
                _sesion.AGREGAR_DOCUMENTO_TRD_WF = perfil.Agregar_documento_trd;

                _sesion.EDITAR_INDICE_WORKFLOW = perfil.Editar_Indice_Workflow;

                // ----- Firmas -----
                _sesion.FIRMA_DIGITAL_DOCUMENTO_WF = perfil.FIRMA_DIGITAL_DOCUMENTO_WF;
                _sesion.ELIMINA_FIRMA_DIGITAL_DOCUMENTO_WF = 0;

                _sesion.AGREGAR_FIRMA = perfil.Agregar_Firma;
                _sesion.AGREGAR_STAMP = perfil.Agregar_Stamp;

                // ============================================================
                // 🔥 3. Variables temporales de Workflow / Visor
                // ============================================================

                _sesion.WF_INTER_SELECION_DOCUMENTO = "";
                _sesion.WF_DETALLES_SESION = "";
                _sesion.WF_TAGSELECCION = "";

                _sesion.WF_ID_DOCUMENTO_SELECCIONADO = 0;
                _sesion.WF_ID_DOCUMENTO_SELECCIONADO_LISTA_RESPUESTA = 0;

                _sesion.WF_GABINETE_SELECCIONADO = "";
                _sesion.WF_GABINETE_SELECCIONADO_LISTA_RESPUESTA = "";
                _sesion.WF_GABINETE_SELECCIONADO_CHAECHE = "";

                _sesion.WF_RUTADOCUMENTO = "";
                _sesion.WF_RUTAWORKFLOW = "";

                _sesion.WF_RUTA_FIRMA = "";
                _sesion.WF_RUTA_TEMPO_WF = "";

                _sesion.WF_NUMERO_TAREAS_SELECCIONADAS_W = 0;

                // ============================================================
                // 🔥 4. RESPUESTA
                // ============================================================

                return new AppResponse<object>
                {
                    Success = true,
                    Message = "PERMISOS_WORKFLOW_ASIGNADOS",
                    Data = null,
                    Meta = AppMetaBuilder.Build(
                        resultadoD, 1, 1,
                        "PermisosUsuarioWorkflowR.AsignaPermisosPerfilUsuarioWorkflow", "")
                };
            }
            catch (Exception ex)
            {
                return new AppResponse<object>
                {
                    Success = false,
                    Message = "Error al asignar permisos de perfil workflow.",
                    ErrorMessage = ex.Message,
                    Data = null
                };
            }
        }

    }
}
