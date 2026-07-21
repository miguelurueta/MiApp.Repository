using MiApp.DTOs.DTOs.Radicacion.PlantillaValidacion;
using MiApp.Repository.DataAccess;
using MiApp.Repository.ErrorController;

namespace MiApp.Repository.Repositorio.Radicador.PlantillaValidacion
{
    public interface ITercerosPlantillaValidacionRepository
    {
        Task<AppResponse<TerceroScriptFormularioDataDto>> SolicitaScriptFormularioAsync(
            int idScript,
            string defaultDbAlias);

        Task<AppResponse<List<object>>> SolicitaValoresRegistroAsync(
            string nombrePlantillaValidacion,
            string campoPrimaryKey,
            int idRegistro,
            IReadOnlyCollection<string> columnas,
            string defaultDbAlias);
    }

    public sealed class TercerosPlantillaValidacionRepository : ITercerosPlantillaValidacionRepository
    {
        private readonly IDapperCrudEngine _dapperCrudEngine;

        public TercerosPlantillaValidacionRepository(IDapperCrudEngine dapperCrudEngine)
        {
            _dapperCrudEngine = dapperCrudEngine;
        }

        public async Task<AppResponse<TerceroScriptFormularioDataDto>> SolicitaScriptFormularioAsync(
            int idScript,
            string defaultDbAlias)
        {
            var result = new QueryResult<TerceroScriptFormularioDataDto>();

            try
            {
                var options = new QueryOptions
                {
                    TableName = "ra_script_actividades rsa",
                    Columns = new List<string>
                    {
                        "rsa.Id_Script AS IdScript",
                        "rsa.NOMBRE_CAMPO AS NombreCampo",
                        "rsa.TIPO_SCRIPT AS TipoScript",
                        "rsp.Plantilla_Validacion_Id_Plantilla_Validacion AS IdPlantillaValidacion",
                        "pv.Nombre_Plantilla AS NombrePlantillaValidacion",
                        "rsa.Estado_Script AS EstadoScript",
                        "pv.Estado_Plantilla AS EstadoPlantilla"
                    },
                    Joins = new List<string>
                    {
                        @"INNER JOIN relacion_script_plantilla rsp
                          ON rsp.script_actividades_id_script = rsa.Id_Script",
                        @"INNER JOIN plantilla_validacion pv
                          ON pv.Id_Plantilla_Validacion = rsp.Plantilla_Validacion_Id_Plantilla_Validacion"
                    },
                    Filters = new Dictionary<string, object>
                    {
                        { "rsa.Id_Script", idScript },
                        { "rsa.Estado_Script", 1 },
                        { "pv.Estado_Plantilla", 1 }
                    },
                    Limit = 1,
                    DefaultAlias = defaultDbAlias
                };

                result = await _dapperCrudEngine.GetAllAsync<TerceroScriptFormularioDataDto>(options);

                if (!result.Success)
                {
                    return new AppResponse<TerceroScriptFormularioDataDto>
                    {
                        Success = false,
                        Message = "Error consultando script de formulario de tercero",
                        ErrorMessage = result.ErrorMessage,
                        Data = null,
                        Meta = AppMetaBuilder.Build(result, 0, 0, nameof(SolicitaScriptFormularioAsync), string.Empty)
                    };
                }

                if (result.Data == null || !result.Data.Any())
                {
                    return new AppResponse<TerceroScriptFormularioDataDto>
                    {
                        Success = true,
                        Message = "NO_RECORD_FOUND",
                        Data = null,
                        Meta = AppMetaBuilder.Build(result, 0, 0, nameof(SolicitaScriptFormularioAsync), string.Empty)
                    };
                }

                return new AppResponse<TerceroScriptFormularioDataDto>
                {
                    Success = true,
                    Message = "YES",
                    Data = result.Data.First(),
                    Meta = AppMetaBuilder.Build(result, 1, 1, nameof(SolicitaScriptFormularioAsync), string.Empty)
                };
            }
            catch (Exception ex)
            {
                return new AppResponse<TerceroScriptFormularioDataDto>
                {
                    Success = false,
                    Message = "Error consultando script de formulario de tercero",
                    ErrorMessage = ex.Message,
                    Data = null,
                    Meta = AppMetaBuilder.Build(result, 0, 0, nameof(SolicitaScriptFormularioAsync), string.Empty)
                };
            }
        }

        public async Task<AppResponse<List<object>>> SolicitaValoresRegistroAsync(
            string nombrePlantillaValidacion,
            string campoPrimaryKey,
            int idRegistro,
            IReadOnlyCollection<string> columnas,
            string defaultDbAlias)
        {
            var result = new QueryResult<object>();

            try
            {
                var safeColumns = columnas
                    .Where(x => !string.IsNullOrWhiteSpace(x))
                    .Select(x => x.Trim())
                    .Distinct(StringComparer.OrdinalIgnoreCase)
                    .ToList();

                if (!safeColumns.Any(x => string.Equals(x, campoPrimaryKey, StringComparison.OrdinalIgnoreCase)))
                {
                    safeColumns.Insert(0, campoPrimaryKey);
                }

                var options = new QueryOptions
                {
                    TableName = nombrePlantillaValidacion,
                    Columns = safeColumns,
                    Filters = new Dictionary<string, object>
                    {
                        { campoPrimaryKey, idRegistro }
                    },
                    DefaultAlias = defaultDbAlias
                };

                result = await _dapperCrudEngine.GetAllAsync<object>(options);

                if (!result.Success)
                {
                    return new AppResponse<List<object>>
                    {
                        Success = false,
                        Message = "Error consultando registro de tercero",
                        ErrorMessage = result.ErrorMessage,
                        Data = null,
                        Meta = AppMetaBuilder.Build(result, 0, 0, nameof(SolicitaValoresRegistroAsync), string.Empty)
                    };
                }

                return new AppResponse<List<object>>
                {
                    Success = true,
                    Message = "YES",
                    Data = result.Data?.ToList() ?? new List<object>(),
                    Meta = AppMetaBuilder.Build(result, result.Data?.Count() ?? 0, 1, nameof(SolicitaValoresRegistroAsync), string.Empty)
                };
            }
            catch (Exception ex)
            {
                return new AppResponse<List<object>>
                {
                    Success = false,
                    Message = "Error consultando registro de tercero",
                    ErrorMessage = ex.Message,
                    Data = null,
                    Meta = AppMetaBuilder.Build(result, 0, 0, nameof(SolicitaValoresRegistroAsync), string.Empty)
                };
            }
        }
    }
}
