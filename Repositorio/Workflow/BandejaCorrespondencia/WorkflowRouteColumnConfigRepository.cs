using System.Text.RegularExpressions;
using MiApp.DTOs.DTOs.Errors;
using MiApp.DTOs.DTOs.Utilidades;
using MiApp.DTOs.DTOs.Workflow.BandejaCorrespondencia;
using MiApp.Repository.DataAccess;
using Microsoft.Extensions.Logging;

namespace MiApp.Repository.Repositorio.Workflow.BandejaCorrespondencia
{
    /// <summary>
    /// Repository que resuelve la metadata dinamica de columnas configuradas para una ruta workflow.
    /// </summary>
    public interface IWorkflowRouteColumnConfigRepository
    {
        /// <summary>
        /// Consulta las columnas configuradas para una ruta workflow y las retorna en un formato apto para consumidores de bandeja dinamica.
        /// </summary>
        /// <param name="request">Solicitud con la ruta workflow, alias de base de datos y modo de listado.</param>
        /// <returns>
        /// AppResponses con la metadata dinamica resuelta.
        /// Retorna "Sin resultados" con una coleccion vacia cuando no hay columnas utilizables.
        /// </returns>
        Task<AppResponses<WorkflowRouteColumnConfigResultDto?>> GetColumnsByRouteAsync(WorkflowRouteColumnConfigRequestDto? request);
    }

    /// <summary>
    /// Implementacion del repository de configuracion dinamica de columnas workflow.
    /// </summary>
    public sealed class WorkflowRouteColumnConfigRepository : IWorkflowRouteColumnConfigRepository
    {
        private static readonly Regex SafeColumnNameRegex = new("^[A-Za-z0-9_]+$", RegexOptions.Compiled | RegexOptions.CultureInvariant);
        private readonly IDapperCrudEngine _dapperCrudEngine;
        private readonly ILogger<WorkflowRouteColumnConfigRepository> _logger;
        private readonly WorkflowRouteColumnConfigValidator _validator;

        public WorkflowRouteColumnConfigRepository(
            IDapperCrudEngine dapperCrudEngine,
            ILogger<WorkflowRouteColumnConfigRepository> logger)
        {
            _dapperCrudEngine = dapperCrudEngine;
            _logger = logger;
            _validator = new WorkflowRouteColumnConfigValidator();
        }

        /// <inheritdoc />
        public async Task<AppResponses<WorkflowRouteColumnConfigResultDto?>> GetColumnsByRouteAsync(WorkflowRouteColumnConfigRequestDto? request)
        {
            var validationErrors = _validator.Validate(request);
            if (validationErrors.Count > 0)
            {
                return new AppResponses<WorkflowRouteColumnConfigResultDto?>
                {
                    success = false,
                    message = validationErrors[0].Message,
                    data = null,
                    errors = validationErrors.Cast<object>().ToArray()
                };
            }

            try
            {
                _logger.LogInformation(
                    "Consultando configuracion_listado_ruta para IdRutaWorkflow {IdRutaWorkflow} en modo {Mode}",
                    request!.IdRutaWorkflow,
                    request.Mode);

                var queryOptions = BuildQueryOptions(request);
                var queryResult = await _dapperCrudEngine.GetAllAsync<ConfiguracionListadoRutaDto>(queryOptions);
                if (queryResult == null || !queryResult.Success)
                {
                    return ErrorResponse(
                        "idRutaWorkflow",
                        "Error consultando configuracion_listado_ruta: " + (queryResult?.Message ?? "Sin respuesta de base de datos"));
                }

                var columns = (queryResult.Data ?? [])
                    .Where(row => IsValidColumnName(row.NombreCampo))
                    .Select(row => MapToDynamicColumn(row, request.Mode))
                    .OrderBy(column => column.Order)
                    .ThenBy(column => column.Key, StringComparer.Ordinal)
                    .ToList();

                var result = new WorkflowRouteColumnConfigResultDto
                {
                    IdRutaWorkflow = request.IdRutaWorkflow,
                    Mode = request.Mode.ToString(),
                    Columns = columns
                };

                if (columns.Count == 0)
                {
                    return new AppResponses<WorkflowRouteColumnConfigResultDto?>
                    {
                        success = true,
                        message = "Sin resultados",
                        data = result,
                        errors = []
                    };
                }

                return new AppResponses<WorkflowRouteColumnConfigResultDto?>
                {
                    success = true,
                    message = "YES",
                    data = result,
                    errors = []
                };
            }
            catch (Exception ex)
            {
                _logger.LogError(
                    ex,
                    "Error consultando configuracion dinamica de columnas para la ruta workflow {IdRutaWorkflow}",
                    request!.IdRutaWorkflow);

                return ErrorResponse("idRutaWorkflow", "Inconsistencia WorkflowRouteColumnConfigRepository " + ex.Message, "Exception");
            }
        }

        private static QueryOptions BuildQueryOptions(WorkflowRouteColumnConfigRequestDto request)
        {
            var modeFilterColumn = request.Mode == WorkflowColumnListMode.ListaGestionTramite
                ? "Lista_gestion_tamite"
                : "Lista_Tarea";

            var modeOrderColumn = request.Mode == WorkflowColumnListMode.ListaGestionTramite
                ? "Orden_lista_gestion_tamite"
                : "Ordena_Tarea";

            return new QueryOptions
            {
                TableName = "configuracion_listado_ruta",
                Columns =
                [
                    "Id_Configuracion AS IdConfiguracion",
                    "Rutas_Workflow_id_Ruta AS RutasWorkflowIdRuta",
                    "id_Campo AS IdCampo",
                    "Nombre_Campo AS NombreCampo",
                    "Tipo_Campo AS TipoCampo",
                    "Lista_Tarea AS ListaTarea",
                    "Ordena_Tarea AS OrdenaTarea",
                    "Prioridad AS Prioridad",
                    "campo_radicado AS CampoRadicado",
                    "campo_tramite AS CampoTramite",
                    "campo_fecha_vence AS CampoFechaVence",
                    "Campo_beneficiario AS CampoBeneficiario",
                    "Lista_gestion_tamite AS ListaGestionTamite",
                    "Orden_lista_gestion_tamite AS OrdenListaGestionTamite",
                    "campo_codigo_barras AS CampoCodigoBarras"
                ],
                Filters = new Dictionary<string, object>
                {
                    ["Rutas_Workflow_id_Ruta"] = request.IdRutaWorkflow,
                    [modeFilterColumn] = 1
                },
                OrderByFields =
                [
                    new OrderByField
                    {
                        Column = modeOrderColumn,
                        Direction = "ASC"
                    },
                    new OrderByField
                    {
                        Column = "Id_Configuracion",
                        Direction = "ASC"
                    }
                ],
                DefaultAlias = request.DefaultDbAlias.Trim()
            };
        }

        private static bool IsValidColumnName(string? columnName)
        {
            return !string.IsNullOrWhiteSpace(columnName) && SafeColumnNameRegex.IsMatch(columnName.Trim());
        }

        private static WorkflowDynamicColumnDefinitionDto MapToDynamicColumn(
            ConfiguracionListadoRutaDto row,
            WorkflowColumnListMode mode)
        {
            var columnName = row.NombreCampo.Trim();
            var order = mode == WorkflowColumnListMode.ListaGestionTramite
                ? row.OrdenListaGestionTamite
                : row.OrdenaTarea;

            return new WorkflowDynamicColumnDefinitionDto
            {
                Key = columnName,
                ColumnName = columnName,
                SqlColumnName = $"DAT.{columnName}",
                DataType = NormalizeDataType(row.TipoCampo),
                Order = order,
                IsVisible = true,
                IsSortable = true,
                IsFilterable = true,
                IsRadicadoField = row.CampoRadicado,
                IsTramiteField = row.CampoTramite,
                IsFechaVenceField = row.CampoFechaVence,
                IsBeneficiarioField = row.CampoBeneficiario,
                IsCodigoBarrasField = row.CampoCodigoBarras
            };
        }

        private static string NormalizeDataType(string? dataType)
        {
            var normalized = dataType?.Trim().ToLowerInvariant();
            return normalized switch
            {
                "varchar" or "char" or "text" => "text",
                "datetime" or "timestamp" => "datetime",
                "date" => "date",
                "int" or "bigint" or "smallint" or "tinyint" or "decimal" or "numeric" or "float" or "double" => "number",
                _ => "text"
            };
        }

        private static AppResponses<WorkflowRouteColumnConfigResultDto?> ErrorResponse(
            string field,
            string message,
            string type = "Solicitud")
        {
            return new AppResponses<WorkflowRouteColumnConfigResultDto?>
            {
                success = false,
                message = message,
                data = null,
                errors =
                [
                    new AppError
                    {
                        Type = type,
                        Field = field,
                        Message = message
                    }
                ]
            };
        }
    }
}
