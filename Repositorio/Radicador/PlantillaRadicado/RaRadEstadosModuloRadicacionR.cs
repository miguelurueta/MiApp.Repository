
using MiApp.DTOs.DTOs.General;
using MiApp.Models.Models.Radicacion.PlantillaRadicado;
using MiApp.Repository.DataAccess;
using MiApp.Repository.ErrorController;


namespace MiApp.Repository.Repositorio.Radicador.PlantillaRadicado
{
    public interface IRaRadEstadosModuloRadicacionR
    {
        Task<AppResponse<List<RaRadEstadosModuloRadicacion>>>
            SolicitaListaEstadosModuloRadicacion(string defaultAlias);

        Task<AppResponse<List<object>>>
            SolicitaListaRadicadosPendientes(
                int IplantillaRadicado,
                int IdUsuarioRadicado,
                string defaultAlias,
                TableRequest request);
    }
    public class RaRadEstadosModuloRadicacionR : IRaRadEstadosModuloRadicacionR
    {
        private readonly IDapperCrudEngine _DaperCrudEngine;

        public RaRadEstadosModuloRadicacionR(IDapperCrudEngine daperCrudEngine)
        {
            _DaperCrudEngine = daperCrudEngine;
        }

        public async Task<AppResponse<List<RaRadEstadosModuloRadicacion>>>
            SolicitaListaEstadosModuloRadicacion(string defaultAlias)
        {
            try
            {
                var opciones = new QueryOptions
                {
                    TableName = "ra_rad_estados_modulo_radicacion",
                    DefaultAlias = defaultAlias,
                    Columns = new List<string>
                    {
                        "id_estado_radicado",
                        "system_plantilla_radicado_id_Plantilla",
                        "id_radicado",
                        "consecutivo_radicado",
                        "fecha_registro",
                        "estado",
                        "remitente",
                        "id_usuario_radicado",
                        "id_tarea_workflow",
                        "tipo_doc_entrante_id_Tipo_Doc_Entrante",
                        "tipo_plantilla_radicado",
                        "log_error_wf_asing"
                    }
                };

                var resultadoD =
                    await _DaperCrudEngine.GetAllAsync<RaRadEstadosModuloRadicacion>(opciones);

                var lista = resultadoD.Data?.ToList() ?? new List<RaRadEstadosModuloRadicacion>();

                return new AppResponse<List<RaRadEstadosModuloRadicacion>>
                {
                    Success = true,
                    Message = "YES",
                    Data = lista,
                    Meta = AppMetaBuilder.Build(
                        resultadoD, 0, 0,
                        "EstadosModulo.SolicitaListaEstados", "")
                };
            }
            catch (Exception ex)
            {
                return new AppResponse<List<RaRadEstadosModuloRadicacion>>
                {
                    Success = false,
                    Message = "Error al obtener los estados del módulo radicación",
                    ErrorMessage = ex.Message,
                    Data = new List<RaRadEstadosModuloRadicacion>(),
                    Meta = null
                };
            }
        }

        public async Task<AppResponse<List<object>>>
            SolicitaListaRadicadosPendientes(
                int IplantillaRadicado,
                int IdUsuarioRadicado,
                string defaultAlias,
                TableRequest request)
        {
            try
            {
                // ============================
                // 1. Paginación segura
                // ============================
                int page = request.PageNumber <= 0 ? 1 : request.PageNumber;
                int pageSize = request.PageSize <= 0 ? 10 : request.PageSize;
                int offset = (page - 1) * pageSize;

                // ==============================================
                // 2. QUERY PRINCIPAL (paginada)
                // ==============================================
                var opciones = new QueryOptions
                {
                    TableName = "ra_rad_estados_modulo_radicacion AS rre",
                    DefaultAlias = defaultAlias,
                    Columns = new List<string>
                    {
                        "rre.id_estado_radicado",
                        "rre.consecutivo_radicado",
                        "rre.remitente",
                        "tde.Descripcion_Doc",
                        "rre.fecha_registro"
                    },
                    Filters = new Dictionary<string, object>
                    {
                        { "rre.id_usuario_radicado", IdUsuarioRadicado },
                        { "rre.system_plantilla_radicado_id_Plantilla", IplantillaRadicado },
                        { "rre.estado", 1 }
                    },
                    Joins = new List<string>
                    {
                        "LEFT JOIN tipo_doc_entrante AS tde " +
                        "ON tde.id_Tipo_Doc_Entrante = rre.tipo_doc_entrante_id_Tipo_Doc_Entrante"
                    },
                    OrderByFields = new List<OrderByField>
                    {
                        new OrderByField
                        {
                            Column = "rre.id_estado_radicado",
                            Direction = "DESC"
                        }
                    },
                    Limit = 20000,
                    Offset = offset
                };

                var resultadoD =
                    await _DaperCrudEngine.GetAllAsync<object>(opciones);

                var lista = resultadoD.Data?.ToList() ?? new List<object>();

                // ==============================================
                // 4. RETORNO DAPER con MetaTable
                // ==============================================
                return new AppResponse<List<object>>
                {
                    Success = true,
                    Message = "YES",
                    Data = lista
                };
            }
            catch (Exception ex)
            {
                return new AppResponse<List<object>>
                {
                    Success = false,
                    Message = "Error al obtener los radicados",
                    ErrorMessage = ex.Message,
                    Data = new List<object>(),
                    Meta = null
                };
            }
        }

    }
}

