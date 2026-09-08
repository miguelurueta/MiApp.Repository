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
        Task<AppResponses<List<ListaRadicadosPendientesRow>>> SolicitaListaRadicadosPendientes(
            int idPlantilla,
            int idUsuarioRadicacion,
            string defaultDbAlias,
            int? limit = null,
            int? offset = null,
            string search = "",
            string sortField = "id_estado_radicado",
            string sortDir = "DESC");

        /// <summary>
        /// Cuenta los radicados pendientes aplicando los mismos filtros funcionales del listado.
        /// </summary>
        Task<AppResponses<int>> CuentaListaRadicadosPendientes(
            int idPlantilla,
            int idUsuarioRadicacion,
            string defaultDbAlias,
            string search = "");
    }

    public sealed class ListaRadicadosPendientesRepository : IListaRadicadosPendientesRepository
    {
        private readonly IDapperCrudEngine _dapperCrudEngine;

        public ListaRadicadosPendientesRepository(IDapperCrudEngine dapperCrudEngine)
        {
            _dapperCrudEngine = dapperCrudEngine;
        }

        public async Task<AppResponses<List<ListaRadicadosPendientesRow>>> SolicitaListaRadicadosPendientes(
            int idPlantilla,
            int idUsuarioRadicacion,
            string defaultDbAlias,
            int? limit = null,
            int? offset = null,
            string search = "",
            string sortField = "id_estado_radicado",
            string sortDir = "DESC")
        {
            if (string.IsNullOrWhiteSpace(defaultDbAlias))
            {
                return new AppResponses<List<ListaRadicadosPendientesRow>>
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
                var options = BuildQueryOptions(
                    idPlantilla,
                    idUsuarioRadicacion,
                    defaultDbAlias,
                    search,
                    NormalizeSortField(sortField),
                    NormalizeSortDirection(sortDir));
                options.Limit = limit;
                options.Offset = offset;

                var result = await _dapperCrudEngine.GetAllAsync<ListaRadicadosPendientesRow>(options);

                if (!result.Success || result.Data == null)
                {
                    return new AppResponses<List<ListaRadicadosPendientesRow>>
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
                    return new AppResponses<List<ListaRadicadosPendientesRow>>
                    {
                        success = true,
                        message = "Sin resultados",
                        errors = [],
                        data = null!
                    };
                }

                return new AppResponses<List<ListaRadicadosPendientesRow>>
                {
                    success = true,
                    message = "OK",
                    errors = [],
                    data = rows
                };
            }
            catch (Exception ex)
            {
                return new AppResponses<List<ListaRadicadosPendientesRow>>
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

        public async Task<AppResponses<int>> CuentaListaRadicadosPendientes(
            int idPlantilla,
            int idUsuarioRadicacion,
            string defaultDbAlias,
            string search = "")
        {
            if (string.IsNullOrWhiteSpace(defaultDbAlias))
            {
                return new AppResponses<int>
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
                    data = 0
                };
            }

            try
            {
                var options = BuildQueryOptions(
                    idPlantilla,
                    idUsuarioRadicacion,
                    defaultDbAlias,
                    search,
                    "id_estado_radicado",
                    "DESC");
                options.RawSelect = "COUNT(*) AS Total";
                options.OrderByFields = [];

                var result = await _dapperCrudEngine.GetAllAsync<ListaRadicadosPendientesTotalRow>(options);
                if (!result.Success || result.Data == null)
                {
                    return new AppResponses<int>
                    {
                        success = false,
                        message = "Error al contar radicados pendientes",
                        errors =
                        [
                            new AppError
                            {
                                Field = "id_usuario_radicado",
                                Message = result.Message,
                                Type = "Repository"
                            }
                        ],
                        data = 0
                    };
                }

                return new AppResponses<int>
                {
                    success = true,
                    message = "OK",
                    errors = [],
                    data = result.Data.FirstOrDefault()?.Total ?? 0
                };
            }
            catch (Exception ex)
            {
                return new AppResponses<int>
                {
                    success = false,
                    message = "Error al contar los radicados pendientes",
                    errors =
                    [
                        new AppError
                        {
                            Field = "id_usuario_radicado",
                            Message = ex.Message,
                            Type = "Exception"
                        }
                    ],
                    data = 0
                };
            }
        }

        private static QueryOptions BuildQueryOptions(
            int idPlantilla,
            int idUsuarioRadicacion,
            string defaultDbAlias,
            string search,
            string sortField,
            string sortDir)
        {
            var options = new QueryOptions
            {
                TableName = "ra_rad_estados_modulo_radicacion",
                RawSelect = string.Join(", ", new[]
                {
                    "ra_rad_estados_modulo_radicacion.id_estado_radicado AS id_estado_radicado",
                    "ra_rad_estados_modulo_radicacion.consecutivo_radicado AS consecutivo_radicado",
                    "ra_rad_estados_modulo_radicacion.remitente AS remitente",
                    "COALESCE(tde.Descripcion_Doc, '') AS tramite",
                    "ra_rad_estados_modulo_radicacion.fecha_registro AS fecha_registro",
                    "COALESCE(ra_rad_estados_modulo_radicacion.id_tarea_workflow, 0) AS id_tarea_workflow"
                }),
                Joins =
                [
                    "LEFT JOIN tipo_doc_entrante AS tde ON tde.id_Tipo_Doc_Entrante = ra_rad_estados_modulo_radicacion.tipo_doc_entrante_id_Tipo_Doc_Entrante"
                ],
                RawConditions =
                [
                    "WHERE ra_rad_estados_modulo_radicacion.system_plantilla_radicado_id_Plantilla = @idPlantilla",
                    "AND ra_rad_estados_modulo_radicacion.id_usuario_radicado = @idUsuarioRadicacion",
                    "AND ra_rad_estados_modulo_radicacion.estado = @estado"
                ],
                RawParameters = new Dictionary<string, object>
                {
                    { "idPlantilla", idPlantilla },
                    { "idUsuarioRadicacion", idUsuarioRadicacion },
                    { "estado", 1 }
                },
                OrderByFields =
                [
                    new OrderByField
                    {
                        Column = sortField,
                        Direction = sortDir
                    }
                ],
                DefaultAlias = defaultDbAlias
            };

            if (!string.IsNullOrWhiteSpace(search))
            {
                options.RawConditions.Add(
                    "AND (ra_rad_estados_modulo_radicacion.consecutivo_radicado LIKE @search OR ra_rad_estados_modulo_radicacion.remitente LIKE @search OR tde.Descripcion_Doc LIKE @search)");
                options.RawParameters["search"] = $"%{search.Trim()}%";
            }

            return options;
        }

        private static string NormalizeSortField(string sortField)
        {
            var allowed = new HashSet<string>(StringComparer.OrdinalIgnoreCase)
            {
                "id_estado_radicado",
                "consecutivo_radicado",
                "remitente",
                "tramite",
                "fecha_registro"
            };

            return allowed.Contains(sortField) ? sortField : "id_estado_radicado";
        }

        private static string NormalizeSortDirection(string sortDir) =>
            string.Equals(sortDir, "ASC", StringComparison.OrdinalIgnoreCase) ? "ASC" : "DESC";

    }

    public sealed class ListaRadicadosPendientesTotalRow
    {
        public int Total { get; set; }
    }
}
