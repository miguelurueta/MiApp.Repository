using MiApp.DTOs.DTOs.Errors;
using MiApp.DTOs.DTOs.Utilidades;
using MiApp.Models.Models.Radicacion.Configuracion;
using MiApp.Repository.DataAccess;

namespace MiApp.Repository.Repositorio.Radicador.PlantillaRadicado
{
    /// <summary>
    /// Repository para consultar la configuración asociada a una plantilla de radicación.
    /// </summary>
    public interface ISolicitaListaEstructuraConfiguracionPlantillaRadicacionRepository
    {
        /// <summary>
        /// Consulta la estructura de configuración para una plantilla de radicación.
        /// </summary>
        /// <param name="idPlantilla">Identificador de la plantilla de radicación.</param>
        /// <param name="defaultDbAlias">Alias de base de datos a utilizar.</param>
        /// <returns>
        /// AppResponses con la lista de configuraciones encontradas.
        /// Si no existen registros, retorna success = true, data = null y message = "Sin resultados".
        /// Si ocurre una excepción, retorna success = false con el detalle del error.
        /// </returns>
        Task<AppResponses<List<RaRadConfigPlantillaRadicacion>?>> SolicitaListaEstructuraConfiguracionPlantillaRadicacionAsync(
            int idPlantilla,
            string defaultDbAlias);
    }

    public sealed class SolicitaListaEstructuraConfiguracionPlantillaRadicacionRepository : ISolicitaListaEstructuraConfiguracionPlantillaRadicacionRepository
    {
        private readonly IDapperCrudEngine _dapperCrudEngine;

        public SolicitaListaEstructuraConfiguracionPlantillaRadicacionRepository(IDapperCrudEngine dapperCrudEngine)
        {
            _dapperCrudEngine = dapperCrudEngine;
        }

        /// <inheritdoc />
        public async Task<AppResponses<List<RaRadConfigPlantillaRadicacion>?>> SolicitaListaEstructuraConfiguracionPlantillaRadicacionAsync(
            int idPlantilla,
            string defaultDbAlias)
        {
            try
            {
                if (idPlantilla <= 0)
                {
                    return Validation("idPlantilla", "IdPlantilla requerido");
                }

                if (string.IsNullOrWhiteSpace(defaultDbAlias))
                {
                    return Validation("defaultDbAlias", "DefaultDbAlias requerido");
                }

                var options = new QueryOptions
                {
                    TableName = "ra_rad_config_plantilla_radicacion",
                    Filters = new Dictionary<string, object>
                    {
                        ["system_plantilla_radicado_id_Plantilla"] = idPlantilla
                    },
                    OrderByFields =
                    [
                        new OrderByField
                        {
                            Column = "id_rad_config_plantilla_radicacion",
                            Direction = "ASC"
                        }
                    ],
                    DefaultAlias = defaultDbAlias.Trim()
                };

                var result = await _dapperCrudEngine.GetAllAsync<RaRadConfigPlantillaRadicacion>(options);
                if (result == null || !result.Success)
                {
                    return new AppResponses<List<RaRadConfigPlantillaRadicacion>?>
                    {
                        success = false,
                        message = "Error al consultar ra_rad_config_plantilla_radicacion",
                        data = null,
                        errors =
                        [
                            new AppError
                            {
                                Type = "Repository",
                                Field = "SolicitaListaEstructuraConfiguracionPlantillaRadicacionAsync",
                                Message = result?.Message ?? "Sin respuesta del motor Dapper"
                            }
                        ]
                    };
                }

                var rows = result.Data?.ToList() ?? [];
                if (rows.Count == 0)
                {
                    return new AppResponses<List<RaRadConfigPlantillaRadicacion>?>
                    {
                        success = true,
                        message = "Sin resultados",
                        data = null,
                        errors = []
                    };
                }

                return new AppResponses<List<RaRadConfigPlantillaRadicacion>?>
                {
                    success = true,
                    message = "OK",
                    data = rows,
                    errors = []
                };
            }
            catch (Exception ex)
            {
                return new AppResponses<List<RaRadConfigPlantillaRadicacion>?>
                {
                    success = false,
                    message = "Error al consultar ra_rad_config_plantilla_radicacion",
                    data = null,
                    errors =
                    [
                        new AppError
                        {
                            Type = "Exception",
                            Field = "SolicitaListaEstructuraConfiguracionPlantillaRadicacionAsync",
                            Message = ex.Message
                        }
                    ]
                };
            }
        }

        private static AppResponses<List<RaRadConfigPlantillaRadicacion>?> Validation(string field, string message)
        {
            return new AppResponses<List<RaRadConfigPlantillaRadicacion>?>
            {
                success = false,
                message = message,
                data = null,
                errors =
                [
                    new AppError
                    {
                        Type = "Validation",
                        Field = field,
                        Message = message
                    }
                ]
            };
        }
    }
}
