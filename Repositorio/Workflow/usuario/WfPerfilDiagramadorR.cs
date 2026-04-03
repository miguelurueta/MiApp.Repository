// ================================================================
//  Namespace solicitado
// ================================================================
namespace MiApp.Repository.Repositorio.Workflow.Usuario
{
    using DocuArchiCore.Abstractions.Security; // Para ISesionWorkflow
    using MiApp.Models.Models.Workflow.Usuario; // Ajusta si tu modelo está en otro namespace
    using MiApp.Repository.DataAccess;
    using MiApp.Repository.ErrorController;
    using System.Collections.Generic;
    using System.Linq;
    using System.Threading.Tasks;

    public interface IWfPerfilDiagramadorR
    {
        Task<AppResponse<object>> SolicitaPerfilDiagramadorUsuarioWorkflow(
            int idUsuarioWorkflow,
            string defaultDbAlias);
        Task<AppResponse<WfPerfilDiagramador>> SolicitaPermisosClaimPerfilUsuarioWorkflow(
            int idUsuarioWorkflow,
            string defaultDbAlias);
    }

    public class WfPerfilDiagramadorR : IWfPerfilDiagramadorR
    {
        private readonly IDapperCrudEngine _DaperCrudEngine;
        private readonly ISesionWorkflow _sesion;

        public WfPerfilDiagramadorR(
            IDapperCrudEngine daperCrudEngine,
            ISesionWorkflow sesion)
        {
            _DaperCrudEngine = daperCrudEngine;
            _sesion = sesion;
        }
        public async Task<AppResponse<WfPerfilDiagramador>> SolicitaPermisosClaimPerfilUsuarioWorkflow(
            int idUsuarioWorkflow,
            string defaultDbAlias)
        {
            try
            {
                var queryOptions = new QueryOptions
                {
                    TableName = "wf_perfil_diagramador",
                    Filters = new Dictionary<string, object>
                    {
                        { "usuario_workflow_idu_suario", idUsuarioWorkflow }
                    },
                    OrderByFields = new List<OrderByField>
                    {
                        new OrderByField { Column = "Usuario_Workflow_idU_suario", Direction = "DESC" }
                    },
                    Limit = 1,
                    DefaultAlias = defaultDbAlias
                };
                var resultadoD = await _DaperCrudEngine
                    .GetAllAsync<WfPerfilDiagramador>(queryOptions);
                if (resultadoD.Success && resultadoD.Data != null && resultadoD.Data.Any())
                {
                    var perfil = resultadoD.Data.First();
                    return new AppResponse<WfPerfilDiagramador>
                    {
                        Success = true,
                        Message = "YES",
                        ErrorMessage = "YES",
                        Data = perfil,
                        Meta = AppMetaBuilder.Build(
                            resultadoD, 1, 1,
                            "WfPerfilDiagramadorR.AsignaPermisosPerfilUsuarioWorkflow",
                            "")
                    };
                }

                return new AppResponse<WfPerfilDiagramador>
                {
                    Success = true,
                    Message = "Sin resultados",
                    ErrorMessage = "YES",
                    Data = new WfPerfilDiagramador
                    {
                        usuario_workflow_idU_suario = idUsuarioWorkflow,
                        IMPORTADOR_RUTA = 0,
                        CREA_FLUJO_TRABAJO = 0,
                        AGREGA_ACTIVIDAD = 0,
                        CONECTA_ACTIVIDAD = 0,
                        ELIMINA_ACTIVIDAD = 0,
                        ELIMINA_CONECTOR = 0,
                        DIAGRAMADOR = 0,
                        MIGRACION = 0
                    },
                    Meta = AppMetaBuilder.Build(
                        resultadoD, 1, 1,
                        "WfPerfilDiagramadorR.AsignaPermisosPerfilUsuarioWorkflow",
                        "")
                };
            }
            catch (Exception ex)
            {
                return new AppResponse<WfPerfilDiagramador>
                {
                    Success = false,
                    Message = "Error consultando perfil Workflow diagramador.",
                    ErrorMessage = ex.Message,
                    Data = null
                };

            }
        }
        /// <summary>
        /// Asigna permisos del perfil Diagramador Workflow directamente a SesionWorkflow.
        /// </summary>
        public async Task<AppResponse<object>> SolicitaPerfilDiagramadorUsuarioWorkflow(
            int idUsuarioWorkflow,
            string defaultDbAlias)
        {
            var resultado = new QueryResult<WfPerfilDiagramador>();

            try
            {
                var queryOptions = new QueryOptions
                {
                    TableName = "wf_perfil_diagramador",
                    Filters = new Dictionary<string, object>
                    {
                        { "usuario_workflow_idu_suario", idUsuarioWorkflow }
                    },
                    OrderByFields = new List<OrderByField>
                    {
                        new OrderByField { Column = "Usuario_Workflow_idU_suario", Direction = "DESC" }
                    },
                    Limit = 1,
                    DefaultAlias = defaultDbAlias
                };

                var resultadoD = await _DaperCrudEngine
                    .GetAllAsync<WfPerfilDiagramador>(queryOptions);

                WfPerfilDiagramador perfil;

                if (resultadoD.Success && resultadoD.Data != null && resultadoD.Data.Any())
                {
                    perfil = resultadoD.Data.First();
                }
                else
                {
                    // Perfil vacío: asignar valores por defecto
                    perfil = new WfPerfilDiagramador
                    {
                        IMPORTADOR_RUTA = 0,
                        CREA_FLUJO_TRABAJO = 0,
                        AGREGA_ACTIVIDAD = 0,
                        CONECTA_ACTIVIDAD = 0,
                        ELIMINA_ACTIVIDAD = 0,
                        ELIMINA_CONECTOR = 0,
                        DIAGRAMADOR = 0,
                        MIGRACION = 0
                    };
                }

                // ============================================================
                // 🔥 ASIGNACIÓN A ISesionWorkflow (_sesion)
                // ============================================================

                _sesion.WF_IMPORTADOR_RUTA = perfil.IMPORTADOR_RUTA;
                _sesion.WF_CREA_FLUJO_TRABAJO = perfil.CREA_FLUJO_TRABAJO;
                _sesion.WF_AGREGA_ACTIVIDAD = perfil.AGREGA_ACTIVIDAD;
                _sesion.WF_CONECTA_ACTIVIDAD = perfil.CONECTA_ACTIVIDAD;
                _sesion.WF_ELIMINA_ACTIVIDAD = perfil.ELIMINA_ACTIVIDAD;
                _sesion.WF_ELIMINA_CONECTOR = perfil.ELIMINA_CONECTOR;
                _sesion.WF_DIAGRAMADOR = perfil.DIAGRAMADOR;
                _sesion.WF_MIGRACION = perfil.MIGRACION;

                return new AppResponse<object>
                {
                    Success = true,
                    Message = "YES",
                    ErrorMessage = "YES",
                    Data = null,
                    Meta = AppMetaBuilder.Build(
                        resultadoD, 1, 1,
                        "WfPerfilDiagramadorR.SolicitaPerfilDiagramadorUsuarioWorkflow",
                        "")
                };
            }
            catch (Exception ex)
            {
                return new AppResponse<object>
                {
                    Success = false,
                    Message = "Error consultando perfil Workflow diagramador.",
                    ErrorMessage = ex.Message,
                    Data = null
                };
            }
        }
    }
}
