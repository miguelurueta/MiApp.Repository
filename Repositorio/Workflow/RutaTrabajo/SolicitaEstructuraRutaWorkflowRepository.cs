using MiApp.Repository.Repositorio.DataAccess;
using MiApp.DTOs.DTOs.Errors;
using MiApp.DTOs.DTOs.Utilidades;
using MiApp.Models.Models.Workflow.RutaTrabajo;
using MiApp.Repository.DataAccess;

namespace MiApp.Repository.Repositorio.Workflow.RutaTrabajo
{
    /// <summary>
    /// Repository para consultar la estructura activa de rutas workflow.
    /// </summary>
    public interface ISolicitaEstructuraRutaWorkflowRepository
    {
        /// <summary>
        /// Consulta las rutas workflow activas registradas en la tabla rutas_workflow.
        /// </summary>
        /// <param name="defaultDbAlias">Alias de base de datos a utilizar.</param>
        /// <returns>
        /// AppResponses con la lista de rutas activas.
        /// Si no hay registros, retorna success = true con data = null y message = "Sin resultados".
        /// Si ocurre una excepción, retorna success = false con el detalle de error.
        /// </returns>
        Task<AppResponses<List<RutasWorkflow>?>> SolicitaEstructuraRutaWorkflowAsync(string defaultDbAlias);

        Task<AppResponses<List<RutasWorkflow>?>> SolicitaEstructuraRutaWorkflowAsync(string defaultDbAlias, DatabaseOperationDiagnostics? diagnostic);
    }

    public sealed class SolicitaEstructuraRutaWorkflowRepository : ISolicitaEstructuraRutaWorkflowRepository
    {
        private readonly IDapperCrudEngine _dapperCrudEngine;

        public SolicitaEstructuraRutaWorkflowRepository(IDapperCrudEngine dapperCrudEngine)
        {
            _dapperCrudEngine = dapperCrudEngine;
        }

        /// <inheritdoc />
        public async Task<AppResponses<List<RutasWorkflow>?>> SolicitaEstructuraRutaWorkflowAsync(string defaultDbAlias)
            => await SolicitaEstructuraRutaWorkflowAsync(defaultDbAlias, null);

        public async Task<AppResponses<List<RutasWorkflow>?>> SolicitaEstructuraRutaWorkflowAsync(string defaultDbAlias, DatabaseOperationDiagnostics? diagnostic)
        {
            try
            {
                if (string.IsNullOrWhiteSpace(defaultDbAlias))
                {
                    return Validation("defaultDbAlias", "DefaultDbAlias requerido");
                }

                var queryOptions = new QueryOptions
                {
                    TableName = "rutas_workflow",
                    Filters = new Dictionary<string, object>
                    {
                        ["Estado_Ruta"] = 1
                    },
                    OrderByFields =
                    [
                        new OrderByField
                        {
                            Column = "id_Ruta",
                            Direction = "ASC"
                        }
                    ],
                    DefaultAlias = defaultDbAlias.Trim()
                };

                var queryResult = await _dapperCrudEngine.GetAllAsync<RutasWorkflow>(queryOptions);
                if (queryResult is { Success: false }) diagnostic?.Capture("read-wf-route", queryResult.Cause);
                if (queryResult == null || !queryResult.Success)
                {
                    return new AppResponses<List<RutasWorkflow>?>
                    {
                        success = false,
                        message = "Error consultando rutas_workflow: " + (queryResult?.Message ?? "Sin respuesta de base de datos"),
                        data = null,
                        errors =
                        [
                            new AppError
                            {
                                Type = "Solicitud",
                                Field = "defaultDbAlias",
                                Message = queryResult?.Message ?? "Sin respuesta de base de datos"
                            }
                        ]
                    };
                }

                var rows = queryResult.Data?.ToList() ?? [];
                if (rows.Count == 0)
                {
                    return new AppResponses<List<RutasWorkflow>?>
                    {
                        success = true,
                        message = "Sin resultados",
                        data = null,
                        errors = []
                    };
                }

                return new AppResponses<List<RutasWorkflow>?>
                {
                    success = true,
                    message = "YES",
                    data = rows,
                    errors = []
                };
            }
            catch (Exception ex)
            {
                diagnostic?.Capture("read-wf-route", ex);
                return new AppResponses<List<RutasWorkflow>?>
                {
                    success = false,
                    message = "Inconsistencia general al consultar rutas_workflow " + ex.Message,
                    data = null,
                    errors =
                    [
                        new AppError
                        {
                            Type = "Exception",
                            Field = "defaultDbAlias",
                            Message = ex.Message
                        }
                    ]
                };
            }
        }

        private static AppResponses<List<RutasWorkflow>?> Validation(string field, string message)
        {
            return new AppResponses<List<RutasWorkflow>?>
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
