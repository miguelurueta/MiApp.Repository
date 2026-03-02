using MiApp.DTOs.DTOs.Errors;
using MiApp.DTOs.DTOs.Utilidades;
using MiApp.Models.Models.Radicacion.Tramite;
using MiApp.Repository.DataAccess;

namespace MiApp.Repository.Repositorio.Radicador.Tramite
{
    public interface IListaRadicadosPendientesRepository
    {
        /// <summary>
        /// Consulta la lista de radicados pendientes por plantilla y usuario radicador.
        /// </summary>
        Task<AppResponses<List<raradestadosmoduloradicacion>>> SolicitaListaRadicadosPendientes(
            int idPlantilla,
            int idUsuarioRadicacion,
            string defaultDbAlias);
    }

    public sealed class ListaRadicadosPendientesRepository : IListaRadicadosPendientesRepository
    {
        private readonly IDapperCrudEngine _dapperCrudEngine;

        public ListaRadicadosPendientesRepository(IDapperCrudEngine dapperCrudEngine)
        {
            _dapperCrudEngine = dapperCrudEngine;
        }

        public async Task<AppResponses<List<raradestadosmoduloradicacion>>> SolicitaListaRadicadosPendientes(
            int idPlantilla,
            int idUsuarioRadicacion,
            string defaultDbAlias)
        {
            if (string.IsNullOrWhiteSpace(defaultDbAlias))
            {
                return new AppResponses<List<raradestadosmoduloradicacion>>
                {
                    success = false,
                    message = "DefaultDbAlias requerido",
                    errors =
                    [
                        new AppError
                        {
                            Field = "defaultDbAlias",
                            Message = "DefaultDbAlias requerido",
                            Type = "Validation"
                        }
                    ],
                    data = []
                };
            }

            try
            {
                var options = new QueryOptions
                {
                    TableName = "ra_rad_estados_modulo_radicacion",
                    Columns =
                    [
                        "id_estado_radicado",
                        "system_plantilla_radicado_id_Plantilla",
                        "consecutivo_radicado",
                        "remitente",
                        "fecha_registro",
                        "id_usuario_radicado",
                        "estado"
                    ],
                    Filters = new Dictionary<string, object>
                    {
                        { "system_plantilla_radicado_id_Plantilla", idPlantilla },
                        { "id_usuario_radicado", idUsuarioRadicacion },
                        { "estado", 1 }
                    },
                    OrderByFields =
                    [
                        new OrderByField
                        {
                            Column = "id_estado_radicado",
                            Direction = "DESC"
                        }
                    ],
                    DefaultAlias = defaultDbAlias
                };

                var result = await _dapperCrudEngine.GetAllAsync<raradestadosmoduloradicacion>(options);

                if (!result.Success || result.Data == null)
                {
                    return new AppResponses<List<raradestadosmoduloradicacion>>
                    {
                        success = false,
                        message = "Error al consultar radicados pendientes",
                        errors =
                        [
                            new AppError
                            {
                                Field = "id_usuario_radicado",
                                Message = result.Message,
                                Type = "Repository"
                            }
                        ],
                        data = []
                    };
                }

                var rows = result.Data.ToList();
                if (rows.Count == 0)
                {
                    return new AppResponses<List<raradestadosmoduloradicacion>>
                    {
                        success = true,
                        message = "Sin resultados",
                        errors = [],
                        data = null!
                    };
                }

                return new AppResponses<List<raradestadosmoduloradicacion>>
                {
                    success = true,
                    message = "OK",
                    errors = [],
                    data = rows
                };
            }
            catch (Exception ex)
            {
                return new AppResponses<List<raradestadosmoduloradicacion>>
                {
                    success = false,
                    message = "Error al obtener los radicados pendientes",
                    errors =
                    [
                        new AppError
                        {
                            Field = "id_usuario_radicado",
                            Message = ex.Message,
                            Type = "Exception"
                        }
                    ],
                    data = []
                };
            }
        }
    }
}
