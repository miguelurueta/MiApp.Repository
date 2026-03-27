using MiApp.DTOs.DTOs.Errors;
using MiApp.DTOs.DTOs.Utilidades;
using MiApp.Models.Models.Workflow.RutaTrabajo;
using MiApp.Repository.DataAccess;

namespace MiApp.Repository.Repositorio.Workflow.RutaTrabajo
{
    /// <summary>
    /// Repository para construir el listado de campos configurados para la gestion de tramites pendientes.
    /// </summary>
    public interface ISolicitaCamposListaGestionCorrespondenciaRepository
    {
        /// <summary>
        /// Consulta los campos activos de la ruta workflow para la lista de gestion de tramites y los retorna concatenados en CSV.
        /// </summary>
        /// <param name="defaultDbAlias">Alias de conexion workflow.</param>
        /// <param name="idRutaWorkflow">Identificador de la ruta workflow.</param>
        /// <returns>AppResponses con la cadena CSV de nombres de campo.</returns>
        Task<AppResponses<string?>> SolicitaCamposListaGestionCorrespondenciaAsync(string defaultDbAlias, int idRutaWorkflow);
    }

    public sealed class SolicitaCamposListaGestionCorrespondenciaRepository : ISolicitaCamposListaGestionCorrespondenciaRepository
    {
        private readonly IDapperCrudEngine _dapperCrudEngine;

        public SolicitaCamposListaGestionCorrespondenciaRepository(IDapperCrudEngine dapperCrudEngine)
        {
            _dapperCrudEngine = dapperCrudEngine;
        }

        public async Task<AppResponses<string?>> SolicitaCamposListaGestionCorrespondenciaAsync(string defaultDbAlias, int idRutaWorkflow)
        {
            try
            {
                if (string.IsNullOrWhiteSpace(defaultDbAlias))
                {
                    return Validation("defaultDbAlias", "DefaultDbAlias requerido");
                }

                if (idRutaWorkflow <= 0)
                {
                    return Validation("idRutaWorkflow", "IdRutaWorkflow requerido");
                }

                var queryOptions = new QueryOptions
                {
                    TableName = "configuracion_listado_ruta",
                    Columns =
                    [
                        "Nombre_Campo"
                    ],
                    Filters = new Dictionary<string, object>
                    {
                        ["Rutas_Workflow_id_Ruta"] = idRutaWorkflow,
                        ["Lista_gestion_tamite"] = 1
                    },
                    OrderByFields =
                    [
                        new OrderByField
                        {
                            Column = "Orden_lista_gestion_tamite",
                            Direction = "ASC"
                        }
                    ],
                    DefaultAlias = defaultDbAlias.Trim()
                };

                var queryResult = await _dapperCrudEngine.GetAllAsync<ConfiguracionListadoRuta>(queryOptions);
                if (queryResult == null || !queryResult.Success)
                {
                    return new AppResponses<string?>
                    {
                        success = false,
                        message = "Error funcion SolicitaCamposListaGestionCorrespondencia " + (queryResult?.Message ?? "Sin respuesta de base de datos"),
                        data = null,
                        errors =
                        [
                            new AppError
                            {
                                Type = "Solicitud",
                                Field = "idRutaWorkflow",
                                Message = queryResult?.Message ?? "Sin respuesta de base de datos"
                            }
                        ]
                    };
                }

                var campos = queryResult.Data?
                    .Select(item => item.Nombre_Campo?.Trim())
                    .Where(nombre => !string.IsNullOrWhiteSpace(nombre))
                    .ToList() ?? [];

                if (campos.Count == 0)
                {
                    return new AppResponses<string?>
                    {
                        success = true,
                        message = "Sin resultados",
                        data = null,
                        errors = []
                    };
                }

                return new AppResponses<string?>
                {
                    success = true,
                    message = "YES",
                    data = string.Join(",", campos),
                    errors = []
                };
            }
            catch (Exception ex)
            {
                return new AppResponses<string?>
                {
                    success = false,
                    message = "Inconsistencia SolicitaCamposListaGestionCorrespondencia " + ex.Message,
                    data = null,
                    errors =
                    [
                        new AppError
                        {
                            Type = "Exception",
                            Field = "idRutaWorkflow",
                            Message = ex.Message
                        }
                    ]
                };
            }
        }

        private static AppResponses<string?> Validation(string field, string message)
        {
            return new AppResponses<string?>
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
