using MiApp.DTOs.DTOs.Errors;
using MiApp.DTOs.DTOs.Utilidades;
using MiApp.Models.Models.Workflow.RutaTrabajo;
using MiApp.Repository.DataAccess;
using System.Text.RegularExpressions;

namespace MiApp.Repository.Repositorio.Workflow.RutaTrabajo
{
    /// <summary>
    /// Repository de migracion de la funcion legacy csfc_verifica_existencia_radicado.
    /// </summary>
    public interface ISolicitaExistenciaRadicadoRutaWorkflowRepository
    {
        /// <summary>
        /// Verifica si el radicado existe en la tabla dinamica dat_adic_tar{nombreRuta}.
        /// </summary>
        /// <param name="consecutivoRadicado">Consecutivo del radicado.</param>
        /// <param name="nombreRuta">Sufijo de la ruta workflow.</param>
        /// <param name="defaultDbAlias">Alias de base de datos.</param>
        /// <returns>Estado de existencia y tarea workflow asociada.</returns>
        Task<AppResponses<SolicitaExistenciaRadicadoRutaWorkflow>> SolicitaExistenciaRadicadoRutaWorkflowAsync(
            string consecutivoRadicado,
            string nombreRuta,
            string defaultDbAlias);
    }

    public sealed class SolicitaExistenciaRadicadoRutaWorkflowRepository : ISolicitaExistenciaRadicadoRutaWorkflowRepository
    {
        private readonly IDapperCrudEngine _dapperCrudEngine;

        public SolicitaExistenciaRadicadoRutaWorkflowRepository(IDapperCrudEngine dapperCrudEngine)
        {
            _dapperCrudEngine = dapperCrudEngine;
        }

        /// <inheritdoc />
        public async Task<AppResponses<SolicitaExistenciaRadicadoRutaWorkflow>> SolicitaExistenciaRadicadoRutaWorkflowAsync(
            string consecutivoRadicado,
            string nombreRuta,
            string defaultDbAlias)
        {
            try
            {
                if (string.IsNullOrWhiteSpace(defaultDbAlias))
                {
                    return Validation("defaultDbAlias", "DefaultDbAlias requerido");
                }

                if (string.IsNullOrWhiteSpace(consecutivoRadicado))
                {
                    return Validation("consecutivoRadicado", "ConsecutivoRadicado requerido");
                }

                if (string.IsNullOrWhiteSpace(nombreRuta))
                {
                    return Validation("nombreRuta", "NombreRuta requerido");
                }

                var ruta = nombreRuta.Trim();
                if (!Regex.IsMatch(ruta, "^[A-Za-z0-9_]+$"))
                {
                    return Validation("nombreRuta", "NombreRuta invalido");
                }

                var queryOptions = new QueryOptions
                {
                    TableName = $"dat_adic_tar{ruta}",
                    Columns =
                    [
                        "RADICADO AS Radicado",
                        "INICIO_TAREAS_WORKFLOW_ID_TAREA AS IdTareaWorkflow"
                    ],
                    Filters = new Dictionary<string, object>
                    {
                        ["RADICADO"] = consecutivoRadicado.Trim()
                    },
                    Limit = 1,
                    DefaultAlias = defaultDbAlias
                };

                var queryResult = await _dapperCrudEngine.GetAllAsync<SolicitaExistenciaRadicadoRutaWorkflow>(queryOptions);
                if (queryResult == null || !queryResult.Success)
                {
                    return new AppResponses<SolicitaExistenciaRadicadoRutaWorkflow>
                    {
                        success = false,
                        message = "Función  csfc_verifica_existencia_radicado dice " + (queryResult?.Message ?? "Sin respuesta de base de datos"),
                        data = new SolicitaExistenciaRadicadoRutaWorkflow
                        {
                            Radicado = consecutivoRadicado.Trim(),
                            IdTareaWorkflow = 0,
                            EstadoExistenciaRadicado = "NO"
                        },
                        errors =
                        [
                            new AppError
                            {
                                Type = "Solicitud",
                                Field = "consecutivoRadicado",
                                Message = queryResult?.Message ?? "Sin respuesta de base de datos"
                            }
                        ]
                    };
                }

                var row = queryResult.Data?.FirstOrDefault();
                if (row == null)
                {
                    return new AppResponses<SolicitaExistenciaRadicadoRutaWorkflow>
                    {
                        success = true,
                        message = "YES",
                        data = new SolicitaExistenciaRadicadoRutaWorkflow
                        {
                            Radicado = consecutivoRadicado.Trim(),
                            IdTareaWorkflow = 0,
                            EstadoExistenciaRadicado = "NO"
                        },
                        errors = []
                    };
                }

                row.Radicado = string.IsNullOrWhiteSpace(row.Radicado) ? consecutivoRadicado.Trim() : row.Radicado;
                row.EstadoExistenciaRadicado = "YES";

                return new AppResponses<SolicitaExistenciaRadicadoRutaWorkflow>
                {
                    success = true,
                    message = "YES",
                    data = row,
                    errors = []
                };
            }
            catch (Exception ex)
            {
                return new AppResponses<SolicitaExistenciaRadicadoRutaWorkflow>
                {
                    success = false,
                    message = "Inconsistencia general función csfc_verifica_existencia_radicado " + ex.Message,
                    data = new SolicitaExistenciaRadicadoRutaWorkflow
                    {
                        Radicado = consecutivoRadicado?.Trim() ?? string.Empty,
                        IdTareaWorkflow = 0,
                        EstadoExistenciaRadicado = "NO"
                    },
                    errors =
                    [
                        new AppError
                        {
                            Type = "Exception",
                            Field = "consecutivoRadicado",
                            Message = ex.Message
                        }
                    ]
                };
            }
        }

        private static AppResponses<SolicitaExistenciaRadicadoRutaWorkflow> Validation(string field, string message)
        {
            return new AppResponses<SolicitaExistenciaRadicadoRutaWorkflow>
            {
                success = false,
                message = message,
                data = new SolicitaExistenciaRadicadoRutaWorkflow
                {
                    EstadoExistenciaRadicado = "NO"
                },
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
