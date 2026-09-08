using System.Diagnostics;
using System.Globalization;
using MiApp.DTOs.DTOs.Errors;
using MiApp.DTOs.DTOs.Utilidades;
using MiApp.Models.Models.GestionCorrespondencia.AgentContext.ContextoHistorico;
using MiApp.Repository.DataAccess;
using Microsoft.Extensions.Logging;

namespace MiApp.Repository.Repositorio.GestionCorrespondencia.GestionRespuesta.AgentContext.ContextoHistorico
{
    public interface IRespuestaHistoricalIncrementalSourceRepository
    {
        Task<AppResponses<List<RespuestaHistoricalIncrementalSourceRow>>> GetNewByIdBatchAsync(
            RespuestaHistoricalIncrementalOptions options);

        Task<AppResponses<List<RespuestaHistoricalIncrementalSourceRow>>> GetUpdatedAtBatchAsync(
            RespuestaHistoricalIncrementalOptions options);

        Task<AppResponses<List<RespuestaHistoricalIncrementalSourceRow>>> GetReconciliationWindowAsync(
            RespuestaHistoricalReconciliationOptions options);
    }

    public sealed class RespuestaHistoricalIncrementalSourceRepository : IRespuestaHistoricalIncrementalSourceRepository
    {
        private const string SourceTableName = "ra_respuesta_radicado";
        private static readonly HashSet<string> AllowedUpdatedAtColumns = new(StringComparer.OrdinalIgnoreCase)
        {
            "UpdatedAt",
            "UPDATED_AT",
            "FechaActualizacionContexto"
        };

        private readonly IDapperCrudEngine _engine;
        private readonly ILogger<RespuestaHistoricalIncrementalSourceRepository> _logger;

        public RespuestaHistoricalIncrementalSourceRepository(
            IDapperCrudEngine engine,
            ILogger<RespuestaHistoricalIncrementalSourceRepository> logger)
        {
            _engine = engine;
            _logger = logger;
        }

        public Task<AppResponses<List<RespuestaHistoricalIncrementalSourceRow>>> GetNewByIdBatchAsync(
            RespuestaHistoricalIncrementalOptions options)
        {
            var validation = ValidateIncrementalOptions(options, requireUpdatedAt: false);
            if (!validation.success)
            {
                return Task.FromResult(validation);
            }

            return QueryAsync(
                options,
                RespuestaHistoricalIncrementalModes.ByIdPlusReconciliation,
                RespuestaHistoricalIncrementalCapabilities.InsertOnly,
                BuildByIdConditions(options, HasTramiteDocumentoFilter(options.TramiteDocumento)),
                reliableUpdatedAtColumn: null);
        }

        public Task<AppResponses<List<RespuestaHistoricalIncrementalSourceRow>>> GetUpdatedAtBatchAsync(
            RespuestaHistoricalIncrementalOptions options)
        {
            var validation = ValidateIncrementalOptions(options, requireUpdatedAt: true);
            if (!validation.success)
            {
                return Task.FromResult(validation);
            }

            var updatedAtColumn = NormalizeUpdatedAtColumn(options.UpdatedAtColumnName);
            return QueryAsync(
                options,
                RespuestaHistoricalIncrementalModes.ByUpdatedAt,
                RespuestaHistoricalIncrementalCapabilities.UpdatedAtIncremental,
                BuildUpdatedAtConditions(options, updatedAtColumn, HasTramiteDocumentoFilter(options.TramiteDocumento)),
                updatedAtColumn);
        }

        public Task<AppResponses<List<RespuestaHistoricalIncrementalSourceRow>>> GetReconciliationWindowAsync(
            RespuestaHistoricalReconciliationOptions options)
        {
            var validation = ValidateReconciliationOptions(options);
            if (!validation.success)
            {
                return Task.FromResult(validation);
            }

            return QueryAsync(
                options,
                RespuestaHistoricalIncrementalModes.Reconciliation,
                RespuestaHistoricalIncrementalCapabilities.Reconciliation,
                BuildReconciliationConditions(options, hasStructuredFilters: false),
                reliableUpdatedAtColumn: null);
        }

        private async Task<AppResponses<List<RespuestaHistoricalIncrementalSourceRow>>> QueryAsync(
            RespuestaHistoricalIncrementalOptions options,
            string mode,
            string capability,
            List<string> rawConditions,
            string? reliableUpdatedAtColumn)
        {
            var query = BuildQueryOptions(
                options.DefaultDbAlias,
                options.TramiteDocumento,
                options.BatchSize,
                rawConditions,
                mode,
                capability,
                reliableUpdatedAtColumn);

            return await ExecuteQueryAsync(query, options.RequestId, options.OperationId, mode, capability);
        }

        private async Task<AppResponses<List<RespuestaHistoricalIncrementalSourceRow>>> QueryAsync(
            RespuestaHistoricalReconciliationOptions options,
            string mode,
            string capability,
            List<string> rawConditions,
            string? reliableUpdatedAtColumn)
        {
            var query = BuildQueryOptions(
                options.DefaultDbAlias,
                tramiteDocumento: null,
                options.BatchSize,
                rawConditions,
                mode,
                capability,
                reliableUpdatedAtColumn);

            return await ExecuteQueryAsync(query, options.RequestId, options.OperationId, mode, capability);
        }

        private async Task<AppResponses<List<RespuestaHistoricalIncrementalSourceRow>>> ExecuteQueryAsync(
            QueryOptions query,
            string requestId,
            string operationId,
            string mode,
            string capability)
        {
            var sw = Stopwatch.StartNew();
            var result = await _engine.GetAllAsync<RespuestaHistoricalIncrementalSourceRow>(query);
            sw.Stop();

            if (!result.Success)
            {
                _logger.LogWarning(
                    "RespuestaHistoricalIncrementalSource query failed requestId={RequestId} operationId={OperationId} mode={Mode} capability={Capability} alias={Alias} durationMs={DurationMs} errorCode={ErrorCode}",
                    requestId,
                    operationId,
                    mode,
                    capability,
                    query.DefaultAlias,
                    sw.ElapsedMilliseconds,
                    result.ErrorCode);

                return Failure<List<RespuestaHistoricalIncrementalSourceRow>>("Repository", SourceTableName, result.ErrorMessage, requestId);
            }

            var rows = result.Data?.ToList() ?? [];
            _logger.LogInformation(
                "RespuestaHistoricalIncrementalSource query requestId={RequestId} operationId={OperationId} mode={Mode} capability={Capability} alias={Alias} detected={Detected} durationMs={DurationMs} metaStatus={MetaStatus}",
                requestId,
                operationId,
                mode,
                capability,
                query.DefaultAlias,
                rows.Count,
                sw.ElapsedMilliseconds,
                rows.Count == 0 ? "empty" : "success");

            return Success(rows, rows.Count == 0 ? "Sin resultados" : "OK", requestId);
        }

        private static QueryOptions BuildQueryOptions(
            string defaultDbAlias,
            string? tramiteDocumento,
            int batchSize,
            List<string> rawConditions,
            string mode,
            string capability,
            string? reliableUpdatedAtColumn)
        {
            var updatedAtSelect = string.IsNullOrWhiteSpace(reliableUpdatedAtColumn)
                ? "NULL AS ReliableUpdatedAt"
                : $"{reliableUpdatedAtColumn} AS ReliableUpdatedAt";

            var filters = new Dictionary<string, object>();
            if (!string.IsNullOrWhiteSpace(tramiteDocumento))
            {
                filters["TRAMITE_DOCUMENTO"] = tramiteDocumento.Trim();
            }

            return new QueryOptions
            {
                TableName = SourceTableName,
                DefaultAlias = defaultDbAlias.Trim(),
                RawSelect = $@"
ID_RESPUESTA_RADICADO AS IdRespuestaRadicado,
TRAMITE_DOCUMENTO AS TramiteDocumento,
RADICADO AS Radicado,
ID_TAREA_WF AS IdTareaWf,
RADICADO_RESPUESTA AS RadicadoRespuesta,
FECHA_REGISTRO AS FechaRegistro,
FECHA_VENCE AS FechaVence,
FECHA_RESPUETA AS FechaRespuesta,
ESTADO_RESPUESTA AS EstadoRespuesta,
ESTADO_APROBACION AS EstadoAprobacion,
TIPO_RESPUESTA AS TipoRespuesta,
TipoRadicado AS TipoRadicado,
ASUNTO AS Asunto,
DESTINATARIO AS Destinatario,
AREA_RESPONSABLE AS AreaResponsable,
USUARIO_RESPONSABLE AS UsuarioResponsable,
ID_IMAGEN_RESPUESTA AS IdImagenRespuesta,
COALESCE({reliableUpdatedAtColumn ?? "FECHA_RESPUETA"}, FECHA_RESPUETA) AS SourceUpdatedAt,
'{mode}' AS DetectionMode,
'{capability}' AS Capability,
{updatedAtSelect}",
                Filters = filters,
                RawConditions = rawConditions,
                OrderByFields =
                [
                    new OrderByField { Column = "ID_RESPUESTA_RADICADO", Direction = "ASC" }
                ],
                Limit = Math.Clamp(batchSize, 1, 1000)
            };
        }

        private static bool HasTramiteDocumentoFilter(string? tramiteDocumento)
        {
            return !string.IsNullOrWhiteSpace(tramiteDocumento);
        }

        private static List<string> BuildByIdConditions(RespuestaHistoricalIncrementalOptions options, bool hasStructuredFilters)
        {
            var prefix = hasStructuredFilters ? "AND" : "WHERE";
            var conditions = new List<string> { $"{prefix} FECHA_RESPUETA IS NOT NULL" };
            var desdeId = options.DesdeIdRespuestaRadicado.GetValueOrDefault();
            if (desdeId > 0)
            {
                conditions.Add($"AND ID_RESPUESTA_RADICADO > {desdeId}");
            }

            var hastaId = options.HastaIdRespuestaRadicado.GetValueOrDefault();
            if (hastaId > 0)
            {
                conditions.Add($"AND ID_RESPUESTA_RADICADO <= {hastaId}");
            }

            return conditions;
        }

        private static List<string> BuildUpdatedAtConditions(
            RespuestaHistoricalIncrementalOptions options,
            string updatedAtColumn,
            bool hasStructuredFilters)
        {
            var conditions = BuildByIdConditions(options, hasStructuredFilters);
            if (options.DesdeFechaActualizacion.HasValue)
            {
                conditions.Add($"AND {updatedAtColumn} > '{FormatSqlDate(options.DesdeFechaActualizacion.Value)}'");
            }

            if (options.HastaFechaActualizacion.HasValue)
            {
                conditions.Add($"AND {updatedAtColumn} <= '{FormatSqlDate(options.HastaFechaActualizacion.Value)}'");
            }

            return conditions;
        }

        private static List<string> BuildReconciliationConditions(
            RespuestaHistoricalReconciliationOptions options,
            bool hasStructuredFilters)
        {
            var prefix = hasStructuredFilters ? "AND" : "WHERE";
            var conditions = new List<string> { $"{prefix} FECHA_RESPUETA IS NOT NULL" };
            var desdeId = options.DesdeIdRespuestaRadicado.GetValueOrDefault();
            if (desdeId > 0)
            {
                conditions.Add($"AND ID_RESPUESTA_RADICADO >= {desdeId}");
            }

            var hastaId = options.HastaIdRespuestaRadicado.GetValueOrDefault();
            if (hastaId > 0)
            {
                conditions.Add($"AND ID_RESPUESTA_RADICADO <= {hastaId}");
            }

            if (options.DesdeFechaRespuesta.HasValue)
            {
                conditions.Add($"AND FECHA_RESPUETA >= '{FormatSqlDate(options.DesdeFechaRespuesta.Value)}'");
            }

            if (options.HastaFechaRespuesta.HasValue)
            {
                conditions.Add($"AND FECHA_RESPUETA <= '{FormatSqlDate(options.HastaFechaRespuesta.Value)}'");
            }

            return conditions;
        }

        private static AppResponses<List<RespuestaHistoricalIncrementalSourceRow>> ValidateIncrementalOptions(
            RespuestaHistoricalIncrementalOptions? options,
            bool requireUpdatedAt)
        {
            if (options == null)
            {
                return Failure<List<RespuestaHistoricalIncrementalSourceRow>>("Validation", "options", "Opciones requeridas", string.Empty);
            }

            if (string.IsNullOrWhiteSpace(options.DefaultDbAlias))
            {
                return Failure<List<RespuestaHistoricalIncrementalSourceRow>>("Validation", "defaultDbAlias", "DefaultDbAlias requerido", options.RequestId);
            }

            if (options.BatchSize <= 0 || options.BatchSize > 1000)
            {
                return Failure<List<RespuestaHistoricalIncrementalSourceRow>>("Validation", "batchSize", "BatchSize debe estar entre 1 y 1000", options.RequestId);
            }

            if (requireUpdatedAt && (!options.SourceHasReliableUpdatedAt || string.IsNullOrWhiteSpace(options.UpdatedAtColumnName)))
            {
                return Failure<List<RespuestaHistoricalIncrementalSourceRow>>("Validation", "updatedAt", "UpdatedAt confiable requerido para modo by_updated_at", options.RequestId);
            }

            if (requireUpdatedAt && string.IsNullOrWhiteSpace(NormalizeUpdatedAtColumn(options.UpdatedAtColumnName)))
            {
                return Failure<List<RespuestaHistoricalIncrementalSourceRow>>("Validation", "updatedAtColumnName", "Columna UpdatedAt no permitida", options.RequestId);
            }

            return Success(new List<RespuestaHistoricalIncrementalSourceRow>(), "OK", options.RequestId);
        }

        private static AppResponses<List<RespuestaHistoricalIncrementalSourceRow>> ValidateReconciliationOptions(
            RespuestaHistoricalReconciliationOptions? options)
        {
            if (options == null)
            {
                return Failure<List<RespuestaHistoricalIncrementalSourceRow>>("Validation", "options", "Opciones requeridas", string.Empty);
            }

            if (string.IsNullOrWhiteSpace(options.DefaultDbAlias))
            {
                return Failure<List<RespuestaHistoricalIncrementalSourceRow>>("Validation", "defaultDbAlias", "DefaultDbAlias requerido", options.RequestId);
            }

            if (options.BatchSize <= 0 || options.BatchSize > 1000)
            {
                return Failure<List<RespuestaHistoricalIncrementalSourceRow>>("Validation", "batchSize", "BatchSize debe estar entre 1 y 1000", options.RequestId);
            }

            return Success(new List<RespuestaHistoricalIncrementalSourceRow>(), "OK", options.RequestId);
        }

        private static string NormalizeUpdatedAtColumn(string? columnName)
        {
            var candidate = columnName?.Trim() ?? string.Empty;
            return AllowedUpdatedAtColumns.Contains(candidate) ? candidate.ToUpperInvariant() : string.Empty;
        }

        private static string FormatSqlDate(DateTime value)
        {
            return value.ToUniversalTime().ToString("yyyy-MM-dd HH:mm:ss.fffffff", CultureInfo.InvariantCulture);
        }

        private static AppResponses<T> Success<T>(T data, string message, string requestId)
        {
            return new AppResponses<T>
            {
                success = true,
                message = message,
                data = data,
                meta = new AppMeta { Status = "success", RequestId = requestId },
                errors = []
            };
        }

        private static AppResponses<T> Failure<T>(string type, string field, string? detail, string requestId)
        {
            var message = string.IsNullOrWhiteSpace(detail) ? "Error repositorio incremental contexto historico" : detail;
            return new AppResponses<T>
            {
                success = false,
                message = message,
                errors =
                [
                    new AppError
                    {
                        Type = type,
                        Field = field,
                        Message = message
                    }
                ],
                meta = new AppMeta { Status = "repository_error", RequestId = requestId }
            };
        }
    }
}
