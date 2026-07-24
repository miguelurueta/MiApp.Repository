using MiApp.DTOs.DTOs.Radicacion.PlantillaValidacion;
using MiApp.Repository.DataAccess;
using MiApp.Repository.ErrorController;

namespace MiApp.Repository.Repositorio.Radicador.PlantillaValidacion
{
    public interface ITercerosPlantillaUbicacionRepository
    {
        Task<AppResponse<bool>> ObtenerEstadoUbicacionAsync(int idScript, string defaultDbAlias);
        Task<AppResponse<List<TerceroCampoOpcionDto>>> ObtenerPaisesAsync(string defaultDbAlias);
        Task<AppResponse<List<TerceroCampoOpcionDto>>> ObtenerDepartamentosPorPaisAsync(int idPais, string defaultDbAlias);
        Task<AppResponse<List<TerceroCampoOpcionDto>>> ObtenerMunicipiosPorDepartamentoAsync(int idDepartamento, string defaultDbAlias);
    }

    public sealed class TercerosPlantillaUbicacionRepository : ITercerosPlantillaUbicacionRepository
    {
        private readonly IDapperCrudEngine _dapperCrudEngine;

        public TercerosPlantillaUbicacionRepository(IDapperCrudEngine dapperCrudEngine)
        {
            _dapperCrudEngine = dapperCrudEngine;
        }

        public async Task<AppResponse<bool>> ObtenerEstadoUbicacionAsync(int idScript, string defaultDbAlias)
        {
            var result = new QueryResult<TerceroUbicacionEstadoDataDto>();

            try
            {
                var options = new QueryOptions
                {
                    TableName = "relacion_script_plantilla rsp",
                    Columns = new List<string> { "COALESCE(pv.Habilita_Ubicacion, 0) AS Habilitada" },
                    Joins = new List<string>
                    {
                        @"INNER JOIN plantilla_validacion pv
                          ON pv.Id_Plantilla_Validacion = rsp.Plantilla_Validacion_Id_Plantilla_Validacion"
                    },
                    Filters = new Dictionary<string, object> { { "rsp.script_actividades_id_script", idScript } },
                    Limit = 1,
                    DefaultAlias = defaultDbAlias
                };

                result = await _dapperCrudEngine.GetAllAsync<TerceroUbicacionEstadoDataDto>(options);
                if (!result.Success)
                {
                    return ErrorBool("Error consultando estado de ubicacion de tercero", result, nameof(ObtenerEstadoUbicacionAsync));
                }

                return new AppResponse<bool>
                {
                    Success = true,
                    Message = "YES",
                    Data = result.Data?.FirstOrDefault()?.Habilitada == 1,
                    Meta = AppMetaBuilder.Build(result, result.Data?.Count() ?? 0, 1, nameof(ObtenerEstadoUbicacionAsync), string.Empty)
                };
            }
            catch (Exception ex)
            {
                return new AppResponse<bool>
                {
                    Success = false,
                    Message = "Error consultando estado de ubicacion de tercero",
                    ErrorMessage = ex.Message,
                    Data = false,
                    Meta = AppMetaBuilder.Build(result, 0, 0, nameof(ObtenerEstadoUbicacionAsync), string.Empty)
                };
            }
        }

        public Task<AppResponse<List<TerceroCampoOpcionDto>>> ObtenerPaisesAsync(string defaultDbAlias)
        {
            return ObtenerOpcionesAsync(
                new QueryOptions
                {
                    TableName = "pais_radicacion",
                    Columns = new List<string> { "Id_Pais_Radicacion AS Id", "Nombre_Pais AS Valor" },
                    Filters = new Dictionary<string, object> { { "Estado_Pais", 1 } },
                    OrderByFields = new List<OrderByField> { new() { Column = "Nombre_Pais", Direction = "ASC" } },
                    DefaultAlias = defaultDbAlias
                },
                nameof(ObtenerPaisesAsync),
                "Error consultando paises de radicacion");
        }

        public Task<AppResponse<List<TerceroCampoOpcionDto>>> ObtenerDepartamentosPorPaisAsync(int idPais, string defaultDbAlias)
        {
            return ObtenerOpcionesAsync(
                new QueryOptions
                {
                    TableName = "depart_radicacion",
                    Columns = new List<string> { "Id_Depart_Radicacion AS Id", "Nombre_Departamento AS Valor" },
                    Filters = new Dictionary<string, object> { { "Pais_Radicacion_Id_Pais_Radicacion", idPais } },
                    OrderByFields = new List<OrderByField> { new() { Column = "Nombre_Departamento", Direction = "ASC" } },
                    DefaultAlias = defaultDbAlias
                },
                nameof(ObtenerDepartamentosPorPaisAsync),
                "Error consultando departamentos de radicacion");
        }

        public Task<AppResponse<List<TerceroCampoOpcionDto>>> ObtenerMunicipiosPorDepartamentoAsync(int idDepartamento, string defaultDbAlias)
        {
            return ObtenerOpcionesAsync(
                new QueryOptions
                {
                    TableName = "municipio_radicacion",
                    Columns = new List<string> { "id_Municipio_Radicacion AS Id", "Nombre_Municipio AS Valor" },
                    Filters = new Dictionary<string, object> { { "Depart_Radicacion_Id_Depart_Radicacion", idDepartamento } },
                    OrderByFields = new List<OrderByField> { new() { Column = "Nombre_Municipio", Direction = "ASC" } },
                    DefaultAlias = defaultDbAlias
                },
                nameof(ObtenerMunicipiosPorDepartamentoAsync),
                "Error consultando municipios de radicacion");
        }

        private async Task<AppResponse<List<TerceroCampoOpcionDto>>> ObtenerOpcionesAsync(QueryOptions options, string operation, string errorMessage)
        {
            var result = new QueryResult<TerceroCampoOpcionDto>();

            try
            {
                result = await _dapperCrudEngine.GetAllAsync<TerceroCampoOpcionDto>(options);
                if (!result.Success)
                {
                    return ErrorOptions(errorMessage, result, operation);
                }

                var data = (result.Data ?? Enumerable.Empty<TerceroCampoOpcionDto>())
                    .Where(x => x.Id > 0 && !string.IsNullOrWhiteSpace(x.Valor))
                    .GroupBy(x => x.Id)
                    .Select(x => x.First())
                    .ToList();

                return new AppResponse<List<TerceroCampoOpcionDto>>
                {
                    Success = true,
                    Message = "YES",
                    Data = data,
                    Meta = AppMetaBuilder.Build(result, data.Count, 1, operation, string.Empty)
                };
            }
            catch (Exception ex)
            {
                return new AppResponse<List<TerceroCampoOpcionDto>>
                {
                    Success = false,
                    Message = errorMessage,
                    ErrorMessage = ex.Message,
                    Data = new List<TerceroCampoOpcionDto>(),
                    Meta = AppMetaBuilder.Build(result, 0, 0, operation, string.Empty)
                };
            }
        }

        private static AppResponse<bool> ErrorBool(string message, QueryResult<TerceroUbicacionEstadoDataDto> result, string operation)
        {
            return new AppResponse<bool>
            {
                Success = false,
                Message = message,
                ErrorMessage = result.ErrorMessage,
                Data = false,
                Meta = AppMetaBuilder.Build(result, 0, 0, operation, string.Empty)
            };
        }

        private static AppResponse<List<TerceroCampoOpcionDto>> ErrorOptions(string message, QueryResult<TerceroCampoOpcionDto> result, string operation)
        {
            return new AppResponse<List<TerceroCampoOpcionDto>>
            {
                Success = false,
                Message = message,
                ErrorMessage = result.ErrorMessage,
                Data = new List<TerceroCampoOpcionDto>(),
                Meta = AppMetaBuilder.Build(result, 0, 0, operation, string.Empty)
            };
        }

        private sealed class TerceroUbicacionEstadoDataDto
        {
            public int Habilitada { get; set; }
        }
    }
}
