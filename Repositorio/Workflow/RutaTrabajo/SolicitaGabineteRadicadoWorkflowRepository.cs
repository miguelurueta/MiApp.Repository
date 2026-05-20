using MiApp.DTOs.DTOs.Errors;
using MiApp.DTOs.DTOs.Utilidades;
using MiApp.Models.Models.Workflow.RutaTrabajo;
using MiApp.Repository.DataAccess;
using System.Text.RegularExpressions;

namespace MiApp.Repository.Repositorio.Workflow.RutaTrabajo
{
    /// <summary>
    /// Repository para resolver metadatos de gabinete a partir de un radicado o una tarea workflow.
    /// </summary>
    public interface ISolicitaGabineteRadicadoWorkflowRepository
    {
        /// <summary>
        /// Consulta metadatos de gabinete por consecutivo de radicado.
        /// </summary>
        Task<AppResponses<RadicadoGabineteWorkflow>> SolicitaPorRadicadoAsync(
            string consecutivoRadicado,
            string nombreRuta,
            string defaultDbAliasWorkflow,
            string defaultDbAliasGabinete);

        /// <summary>
        /// Consulta metadatos de gabinete por id de tarea workflow.
        /// </summary>
        Task<AppResponses<RadicadoGabineteWorkflow>> SolicitaPorIdTareaWorkflowAsync(
            long idTareaWorkflow,
            string nombreRuta,
            string defaultDbAliasWorkflow,
            string defaultDbAliasGabinete);
    }

    public sealed class SolicitaGabineteRadicadoWorkflowRepository : ISolicitaGabineteRadicadoWorkflowRepository
    {
        private static readonly Regex SafeRouteRegex = new("^[A-Za-z0-9_]+$", RegexOptions.Compiled);
        private readonly IDapperCrudEngine _dapperCrudEngine;

        public SolicitaGabineteRadicadoWorkflowRepository(IDapperCrudEngine dapperCrudEngine)
        {
            _dapperCrudEngine = dapperCrudEngine;
        }

        /// <inheritdoc />
        public async Task<AppResponses<RadicadoGabineteWorkflow>> SolicitaPorRadicadoAsync(
            string consecutivoRadicado,
            string nombreRuta,
            string defaultDbAliasWorkflow,
            string defaultDbAliasGabinete)
        {
            try
            {
                if (string.IsNullOrWhiteSpace(defaultDbAliasWorkflow))
                {
                    return Validation("defaultDbAliasWorkflow", "DefaultDbAliasWorkflow requerido");
                }

                if (string.IsNullOrWhiteSpace(defaultDbAliasGabinete))
                {
                    return Validation("defaultDbAliasGabinete", "DefaultDbAliasGabinete requerido");
                }

                if (string.IsNullOrWhiteSpace(consecutivoRadicado))
                {
                    return Validation("consecutivoRadicado", "ConsecutivoRadicado requerido");
                }

                var ruta = NormalizeRuta(nombreRuta);
                if (ruta == null)
                {
                    return Validation("Nombre_Ruta", "Nombre_Ruta invalido");
                }

                var rowResult = await QueryRowByRadicadoAsync(
                    consecutivoRadicado.Trim(),
                    ruta,
                    defaultDbAliasWorkflow.Trim());

                if (!rowResult.success)
                {
                    return rowResult;
                }

                if (rowResult.data.EstadoExistenciaRadicado == "NO")
                {
                    rowResult.data.Radicado = consecutivoRadicado.Trim();
                    return rowResult;
                }

                await ResolveNombreGabineteAsync(rowResult.data, defaultDbAliasGabinete.Trim());
                return EnsureNombreGabineteRequerido(rowResult.data);
            }
            catch (Exception ex)
            {
                return ExceptionResult("consecutivoRadicado", ex.Message);
            }
        }

        /// <inheritdoc />
        public async Task<AppResponses<RadicadoGabineteWorkflow>> SolicitaPorIdTareaWorkflowAsync(
            long idTareaWorkflow,
            string nombreRuta,
            string defaultDbAliasWorkflow,
            string defaultDbAliasGabinete)
        {
            try
            {
                if (string.IsNullOrWhiteSpace(defaultDbAliasWorkflow))
                {
                    return Validation("defaultDbAliasWorkflow", "DefaultDbAliasWorkflow requerido");
                }

                if (string.IsNullOrWhiteSpace(defaultDbAliasGabinete))
                {
                    return Validation("defaultDbAliasGabinete", "DefaultDbAliasGabinete requerido");
                }

                if (idTareaWorkflow <= 0)
                {
                    return Validation("idTareaWorkflow", "IdTareaWorkflow requerido");
                }

                var ruta = NormalizeRuta(nombreRuta);
                if (ruta == null)
                {
                    return Validation("Nombre_Ruta", "Nombre_Ruta invalido");
                }

                var rowResult = await QueryRowByIdTareaAsync(
                    idTareaWorkflow,
                    ruta,
                    defaultDbAliasWorkflow.Trim());

                if (!rowResult.success)
                {
                    return rowResult;
                }

                if (rowResult.data.EstadoExistenciaRadicado == "NO")
                {
                    return rowResult;
                }

                await ResolveNombreGabineteAsync(rowResult.data, defaultDbAliasGabinete.Trim());
                return EnsureNombreGabineteRequerido(rowResult.data);
            }
            catch (Exception ex)
            {
                return ExceptionResult("idTareaWorkflow", ex.Message);
            }
        }

        private async Task<AppResponses<RadicadoGabineteWorkflow>> QueryRowByRadicadoAsync(
            string consecutivoRadicado,
            string nombreRuta,
            string defaultDbAliasWorkflow)
        {
            try
            {
                var queryOptions = new QueryOptions
                {
                    TableName = $"dat_adic_tar{nombreRuta}",
                    Columns =
                    [
                        "RADICADO AS Radicado",
                        "INICIO_TAREAS_WORKFLOW_ID_TAREA AS IdTareaWorkflow",
                        "ID_GABINETE AS IdGabinete"
                    ],
                    Filters = new Dictionary<string, object>
                    {
                        ["RADICADO"] = consecutivoRadicado
                    },
                    Limit = 1,
                    DefaultAlias = defaultDbAliasWorkflow
                };

                var queryResult = await _dapperCrudEngine.GetAllAsync<RadicadoGabineteWorkflow>(queryOptions);
                return BuildDynamicTableResponse(queryResult);
            }
            catch (Exception ex)
            {
                return ExceptionResult("QueryRowByRadicadoAsync", ex.Message);
            }
        }

        private async Task<AppResponses<RadicadoGabineteWorkflow>> QueryRowByIdTareaAsync(
            long idTareaWorkflow,
            string nombreRuta,
            string defaultDbAliasWorkflow)
        {
            try
            {
                var queryOptions = new QueryOptions
                {
                    TableName = $"dat_adic_tar{nombreRuta}",
                    Columns =
                    [
                        "RADICADO AS Radicado",
                        "INICIO_TAREAS_WORKFLOW_ID_TAREA AS IdTareaWorkflow",
                        "ID_GABINETE AS IdGabinete"
                    ],
                    Filters = new Dictionary<string, object>
                    {
                        ["INICIO_TAREAS_WORKFLOW_ID_TAREA"] = idTareaWorkflow
                    },
                    Limit = 1,
                    DefaultAlias = defaultDbAliasWorkflow
                };

                var queryResult = await _dapperCrudEngine.GetAllAsync<RadicadoGabineteWorkflow>(queryOptions);
                return BuildDynamicTableResponse(queryResult);
            }
            catch (Exception ex)
            {
                return ExceptionResult("QueryRowByIdTareaAsync", ex.Message);
            }
        }

        private AppResponses<RadicadoGabineteWorkflow> BuildDynamicTableResponse(QueryResult<RadicadoGabineteWorkflow>? queryResult)
        {
            try
            {
                if (queryResult == null || !queryResult.Success)
                {
                    return new AppResponses<RadicadoGabineteWorkflow>
                    {
                        success = false,
                        message = "Error consultando tabla dinamica workflow: " + (queryResult?.Message ?? "Sin respuesta de base de datos"),
                        data = new RadicadoGabineteWorkflow(),
                        errors =
                        [
                            new AppError
                            {
                                Type = "Solicitud",
                                Field = "dat_adic_tar",
                                Message = queryResult?.Message ?? "Sin respuesta de base de datos"
                            }
                        ]
                    };
                }

                var row = queryResult.Data?.FirstOrDefault();
                if (row == null)
                {
                    return new AppResponses<RadicadoGabineteWorkflow>
                    {
                        success = true,
                        message = "YES",
                        data = new RadicadoGabineteWorkflow
                        {
                            EstadoExistenciaRadicado = "NO"
                        },
                        errors = []
                    };
                }

                row.EstadoExistenciaRadicado = "YES";
                return new AppResponses<RadicadoGabineteWorkflow>
                {
                    success = true,
                    message = "YES",
                    data = row,
                    errors = []
                };
            }
            catch (Exception ex)
            {
                return ExceptionResult("BuildDynamicTableResponse", ex.Message);
            }
        }

        private async Task ResolveNombreGabineteAsync(RadicadoGabineteWorkflow row, string defaultDbAliasGabinete)
        {
            try
            {
                if (row.IdGabinete <= 0)
                {
                    row.NombreGabinete = string.Empty;
                    return;
                }

                var queryGabinete = new QueryOptions
                {
                    TableName = "configuracion_gabinete",
                    Columns =
                    [
                        "Nombre_Gabinete AS NombreGabinete"
                    ],
                    Filters = new Dictionary<string, object>
                    {
                        ["id_Gabinete"] = row.IdGabinete
                    },
                    Limit = 1,
                    DefaultAlias = defaultDbAliasGabinete
                };

                var gabineteResult = await _dapperCrudEngine.GetAllAsync<RadicadoGabineteWorkflow>(queryGabinete);
                if (gabineteResult == null || !gabineteResult.Success)
                {
                    row.NombreGabinete = string.Empty;
                    return;
                }

                var gabineteRow = gabineteResult.Data?.FirstOrDefault();
                row.NombreGabinete = gabineteRow?.NombreGabinete?.Trim() ?? string.Empty;
            }
            catch
            {
                row.NombreGabinete = string.Empty;
            }
        }

        private static string? NormalizeRuta(string nombreRuta)
        {
            try
            {
                if (string.IsNullOrWhiteSpace(nombreRuta))
                {
                    return null;
                }

                var trimmed = nombreRuta.Trim();
                return SafeRouteRegex.IsMatch(trimmed) ? trimmed : null;
            }
            catch
            {
                return null;
            }
        }

        private static AppResponses<RadicadoGabineteWorkflow> Validation(string field, string message)
        {
            return new AppResponses<RadicadoGabineteWorkflow>
            {
                success = false,
                message = message,
                data = new RadicadoGabineteWorkflow(),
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

        private static AppResponses<RadicadoGabineteWorkflow> EnsureNombreGabineteRequerido(RadicadoGabineteWorkflow data)
        {
            if (string.IsNullOrWhiteSpace(data.NombreGabinete))
            {
                return new AppResponses<RadicadoGabineteWorkflow>
                {
                    success = false,
                    message = "NombreGabinete requerido",
                    data = data,
                    errors =
                    [
                        new AppError
                        {
                            Type = "Validation",
                            Field = "NombreGabinete",
                            Message = "No fue posible resolver el nombre del gabinete para el documento."
                        }
                    ]
                };
            }

            return new AppResponses<RadicadoGabineteWorkflow>
            {
                success = true,
                message = "YES",
                data = data,
                errors = []
            };
        }

        private static AppResponses<RadicadoGabineteWorkflow> ExceptionResult(string field, string errorMessage)
        {
            return new AppResponses<RadicadoGabineteWorkflow>
            {
                success = false,
                message = "Inconsistencia general al consultar gabinete workflow " + errorMessage,
                data = new RadicadoGabineteWorkflow(),
                errors =
                [
                    new AppError
                    {
                        Type = "Exception",
                        Field = field,
                        Message = errorMessage
                    }
                ]
            };
        }
    }
}
