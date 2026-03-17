using MiApp.DTOs.DTOs.Errors;
using MiApp.DTOs.DTOs.Utilidades;
using MiApp.Models.Models.Workflow.RutaTrabajo;
using MiApp.Repository.DataAccess;

namespace MiApp.Repository.Repositorio.Workflow.RutaTrabajo
{
    /// <summary>
    /// Repository para consultar la configuracion del listado asociada a una ruta workflow.
    /// </summary>
    public interface ISolicitaEstructuraConfiguracionListadoRutaRepository
    {
        /// <summary>
        /// Consulta la configuracion del listado configurada para una ruta workflow.
        /// </summary>
        /// <param name="idRuta">Identificador de la ruta workflow.</param>
        /// <param name="defaultDbAlias">Alias de base de datos a utilizar.</param>
        /// <returns>
        /// AppResponses con la lista de configuraciones encontradas.
        /// Si no hay registros, retorna success = true con data = null y message = "Sin resultados".
        /// Si ocurre una excepción, retorna success = false con el detalle del error.
        /// </returns>
        Task<AppResponses<List<ConfiguracionListadoRuta>?>> SolicitaEstructuraConfiguracionListadoRutaAsync(
            int idRuta,
            string defaultDbAlias);
    }

    public sealed class SolicitaEstructuraConfiguracionListadoRutaRepository : ISolicitaEstructuraConfiguracionListadoRutaRepository
    {
        private readonly IDapperCrudEngine _dapperCrudEngine;

        public SolicitaEstructuraConfiguracionListadoRutaRepository(IDapperCrudEngine dapperCrudEngine)
        {
            _dapperCrudEngine = dapperCrudEngine;
        }

        /// <inheritdoc />
        public async Task<AppResponses<List<ConfiguracionListadoRuta>?>> SolicitaEstructuraConfiguracionListadoRutaAsync(
            int idRuta,
            string defaultDbAlias)
        {
            try
            {
                if (idRuta <= 0)
                {
                    return Validation("idRuta", "IdRuta requerido");
                }

                if (string.IsNullOrWhiteSpace(defaultDbAlias))
                {
                    return Validation("defaultDbAlias", "DefaultDbAlias requerido");
                }

                var queryOptions = new QueryOptions
                {
                    TableName = "configuracion_listado_ruta",
                    Filters = new Dictionary<string, object>
                    {
                        ["Rutas_Workflow_id_Ruta"] = idRuta
                    },
                    OrderByFields =
                    [
                        new OrderByField
                        {
                            Column = "Prioridad",
                            Direction = "ASC"
                        },
                        new OrderByField
                        {
                            Column = "Ordena_Tarea",
                            Direction = "ASC"
                        }
                    ],
                    DefaultAlias = defaultDbAlias.Trim()
                };

                var queryResult = await _dapperCrudEngine.GetAllAsync<ConfiguracionListadoRuta>(queryOptions);
                if (queryResult == null || !queryResult.Success)
                {
                    return new AppResponses<List<ConfiguracionListadoRuta>?>
                    {
                        success = false,
                        message = "Error consultando configuracion_listado_ruta: " + (queryResult?.Message ?? "Sin respuesta de base de datos"),
                        data = null,
                        errors =
                        [
                            new AppError
                            {
                                Type = "Solicitud",
                                Field = "idRuta",
                                Message = queryResult?.Message ?? "Sin respuesta de base de datos"
                            }
                        ]
                    };
                }

                var rows = queryResult.Data?.ToList() ?? [];
                if (rows.Count == 0)
                {
                    return new AppResponses<List<ConfiguracionListadoRuta>?>
                    {
                        success = true,
                        message = "Sin resultados",
                        data = null,
                        errors = []
                    };
                }

                return new AppResponses<List<ConfiguracionListadoRuta>?>
                {
                    success = true,
                    message = "YES",
                    data = rows,
                    errors = []
                };
            }
            catch (Exception ex)
            {
                return new AppResponses<List<ConfiguracionListadoRuta>?>
                {
                    success = false,
                    message = "Inconsistencia general al consultar configuracion_listado_ruta " + ex.Message,
                    data = null,
                    errors =
                    [
                        new AppError
                        {
                            Type = "Exception",
                            Field = "idRuta",
                            Message = ex.Message
                        }
                    ]
                };
            }
        }

        private static AppResponses<List<ConfiguracionListadoRuta>?> Validation(string field, string message)
        {
            return new AppResponses<List<ConfiguracionListadoRuta>?>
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
