using System.Diagnostics;
using MiApp.DTOs.DTOs.Errors;
using MiApp.DTOs.DTOs.Utilidades;
using MiApp.Models.Models.GestionCorrespondencia.AgentContext.ContextoHistorico;
using MiApp.Repository.DataAccess;
using Microsoft.Extensions.Logging;
using static MiApp.Repository.Repositorio.GestionCorrespondencia.GestionRespuesta.AgentContext.ContextoHistorico.RespuestaHistoricalPersistenceRepositoryHelpers;

namespace MiApp.Repository.Repositorio.GestionCorrespondencia.GestionRespuesta.AgentContext.ContextoHistorico
{
    public interface IRespuestaHistoricalContextIndexRepository
    {
        Task<AppResponses<int>> InsertAsync(RespuestaHistoricalContextIndexRecord record, string defaultDbAlias, string requestId);
        Task<AppResponses<List<RespuestaHistoricalContextIndexRecord>>> GetByIdRespuestaRadicadoAsync(long idRespuestaRadicado, string defaultDbAlias, string requestId);
    }

    public interface IRespuestaHistoricalDocumentIndexRepository
    {
        Task<AppResponses<int>> InsertAsync(RespuestaHistoricalDocumentIndexRecord record, string defaultDbAlias, string requestId);
        Task<AppResponses<int>> InsertFragmentAsync(RespuestaHistoricalDocumentFragmentRecord record, string defaultDbAlias, string requestId);
        Task<AppResponses<bool>> ExistsFragmentHashAsync(string fragmentHash, string defaultDbAlias, string requestId);
        Task<AppResponses<int>> DeleteFragmentsByDocumentContextIdAsync(long documentContextId, string defaultDbAlias, string requestId);
        Task<AppResponses<int>> CountFragmentsByDocumentContextIdsAsync(IReadOnlyCollection<long> documentContextIds, string defaultDbAlias, string requestId);
        Task<AppResponses<int>> UpdateExtractionAsync(RespuestaHistoricalDocumentIndexRecord record, string defaultDbAlias, string requestId);
        Task<AppResponses<List<RespuestaHistoricalDocumentIndexRecord>>> GetByStableSourceIdAsync(string stableSourceId, string defaultDbAlias, string requestId);
        Task<AppResponses<List<RespuestaHistoricalDocumentIndexRecord>>> SearchByIdRespuestaRadicadoAsync(long idRespuestaRadicado, bool includeFailed, string defaultDbAlias, string requestId);
        Task<AppResponses<List<RespuestaHistoricalDocumentIndexRecord>>> SearchByRangeAsync(long desdeIdRespuestaRadicado, long hastaIdRespuestaRadicado, IReadOnlyCollection<string> statuses, int maxRegistros, string defaultDbAlias, string requestId);
        Task<AppResponses<List<RespuestaHistoricalDocumentIndexRecord>>> SearchByStableSourceIdsAsync(IReadOnlyCollection<string> stableSourceIds, string defaultDbAlias, string requestId);
    }

    public interface IRespuestaHistoricalContextEventRepository
    {
        Task<AppResponses<int>> InsertAsync(RespuestaHistoricalContextEventRecord record, string defaultDbAlias, string requestId);
        Task<AppResponses<List<RespuestaHistoricalContextEventRecord>>> SearchByOperationAsync(string operationId, string defaultDbAlias, string requestId);
        Task<AppResponses<List<RespuestaHistoricalContextEventRecord>>> SearchFailedAsync(string? errorCode, int maxRegistros, string defaultDbAlias, string requestId);
    }

    public interface IRespuestaHistoricalIndexOperationRepository
    {
        Task<AppResponses<int>> InsertAsync(RespuestaHistoricalIndexOperationRecord record, string defaultDbAlias, string requestId);
        Task<AppResponses<List<RespuestaHistoricalIndexOperationRecord>>> GetByOperationIdAsync(string operationId, string defaultDbAlias, string requestId);
        Task<AppResponses<List<RespuestaHistoricalIndexOperationRecord>>> GetRecentAsync(int maxRegistros, string defaultDbAlias, string requestId);
    }

    public interface IRespuestaHistoricalContextCheckpointRepository
    {
        Task<AppResponses<int>> InsertAsync(RespuestaHistoricalContextCheckpointRecord record, string defaultDbAlias, string requestId);
        Task<AppResponses<List<RespuestaHistoricalContextCheckpointRecord>>> GetByProcessAsync(string processName, string checkpointType, string defaultDbAlias, string requestId);
        Task<AppResponses<List<RespuestaHistoricalContextCheckpointRecord>>> GetRecentAsync(int maxRegistros, string defaultDbAlias, string requestId);
    }

    public sealed class RespuestaHistoricalContextIndexRepository : IRespuestaHistoricalContextIndexRepository
    {
        private const string TableName = "ra_context_history_context_index";
        private readonly IDapperCrudEngine _engine;
        private readonly ILogger<RespuestaHistoricalContextIndexRepository> _logger;

        public RespuestaHistoricalContextIndexRepository(
            IDapperCrudEngine engine,
            ILogger<RespuestaHistoricalContextIndexRepository> logger)
        {
            _engine = engine;
            _logger = logger;
        }

        public Task<AppResponses<int>> InsertAsync(RespuestaHistoricalContextIndexRecord record, string defaultDbAlias, string requestId)
        {
            if (record == null)
            {
                return Task.FromResult(Validation<int>("record", "Registro requerido", requestId));
            }

            if (record.id_respuesta_radicado <= 0)
            {
                return Task.FromResult(Validation<int>("id_respuesta_radicado", "IdRespuestaRadicado requerido", requestId));
            }

            EnsureAuditDates(record);
            return InsertRecordAsync(_engine, _logger, TableName, record, defaultDbAlias, requestId, "context_index");
        }

        public Task<AppResponses<List<RespuestaHistoricalContextIndexRecord>>> GetByIdRespuestaRadicadoAsync(long idRespuestaRadicado, string defaultDbAlias, string requestId)
        {
            if (idRespuestaRadicado <= 0)
            {
                return Task.FromResult(Validation<List<RespuestaHistoricalContextIndexRecord>>("idRespuestaRadicado", "IdRespuestaRadicado requerido", requestId));
            }

            return QueryRecordsAsync<RespuestaHistoricalContextIndexRecord>(
                _engine,
                _logger,
                TableName,
                defaultDbAlias,
                requestId,
                "context_index_get_by_respuesta",
                new Dictionary<string, object> { ["id_respuesta_radicado"] = idRespuestaRadicado });
        }
    }

    public sealed class RespuestaHistoricalDocumentIndexRepository : IRespuestaHistoricalDocumentIndexRepository
    {
        private const string TableName = "ra_context_history_document_index";
        private const string FragmentTableName = "ra_context_history_document_fragment";
        private readonly IDapperCrudEngine _engine;
        private readonly ILogger<RespuestaHistoricalDocumentIndexRepository> _logger;

        public RespuestaHistoricalDocumentIndexRepository(
            IDapperCrudEngine engine,
            ILogger<RespuestaHistoricalDocumentIndexRepository> logger)
        {
            _engine = engine;
            _logger = logger;
        }

        public Task<AppResponses<int>> InsertAsync(RespuestaHistoricalDocumentIndexRecord record, string defaultDbAlias, string requestId)
        {
            if (record == null)
            {
                return Task.FromResult(Validation<int>("record", "Registro requerido", requestId));
            }

            if (string.IsNullOrWhiteSpace(record.stable_source_id))
            {
                return Task.FromResult(Validation<int>("stable_source_id", "StableSourceId requerido", requestId));
            }

            if (string.IsNullOrWhiteSpace(record.gabinete))
            {
                return Task.FromResult(Validation<int>("gabinete", "Gabinete requerido", requestId));
            }

            if (record.id_documento <= 0)
            {
                return Task.FromResult(Validation<int>("id_documento", "IdDocumento requerido", requestId));
            }

            EnsureAuditDates(record);
            return InsertRecordAsync(_engine, _logger, TableName, record, defaultDbAlias, requestId, "document_index");
        }

        public Task<AppResponses<int>> InsertFragmentAsync(RespuestaHistoricalDocumentFragmentRecord record, string defaultDbAlias, string requestId)
        {
            if (record == null)
            {
                return Task.FromResult(Validation<int>("record", "Registro requerido", requestId));
            }

            if (record.document_context_id <= 0)
            {
                return Task.FromResult(Validation<int>("document_context_id", "DocumentContextId requerido", requestId));
            }

            if (string.IsNullOrWhiteSpace(record.fragment_id))
            {
                return Task.FromResult(Validation<int>("fragment_id", "FragmentId requerido", requestId));
            }

            if (record.sequence <= 0)
            {
                return Task.FromResult(Validation<int>("sequence", "Sequence requerido", requestId));
            }

            record.created_at = record.created_at == default ? DateTime.UtcNow : record.created_at;
            return InsertRecordAsync(_engine, _logger, FragmentTableName, record, defaultDbAlias, requestId, "document_fragment");
        }

        public async Task<AppResponses<bool>> ExistsFragmentHashAsync(string fragmentHash, string defaultDbAlias, string requestId)
        {
            if (string.IsNullOrWhiteSpace(fragmentHash))
            {
                return Validation<bool>("fragment_hash", "FragmentHash requerido", requestId);
            }

            var result = await QueryRecordsAsync<RespuestaHistoricalDocumentFragmentRecord>(
                _engine,
                _logger,
                FragmentTableName,
                defaultDbAlias,
                requestId,
                "document_fragment_exists_hash",
                new Dictionary<string, object> { ["fragment_hash"] = fragmentHash.Trim() },
                rawConditions: null,
                limit: 1);

            if (!result.success)
            {
                return Failure<bool>("Repository", "document_fragment_exists_hash", result.message, requestId);
            }

            var exists = result.data?.Count > 0;
            return new AppResponses<bool>
            {
                success = true,
                message = exists ? "Existe" : "No existe",
                data = exists,
                meta = new AppMeta { Status = exists ? "exists" : "empty", RequestId = requestId, Total = exists ? 1 : 0 },
                errors = []
            };
        }

        public async Task<AppResponses<int>> DeleteFragmentsByDocumentContextIdAsync(long documentContextId, string defaultDbAlias, string requestId)
        {
            if (documentContextId <= 0)
            {
                return Validation<int>("document_context_id", "DocumentContextId requerido", requestId);
            }

            var options = new QueryOptions
            {
                TableName = FragmentTableName,
                DefaultAlias = defaultDbAlias,
                Filters = new Dictionary<string, object>
                {
                    ["document_context_id"] = documentContextId
                },
                EnableAudit = true
            };

            var sw = Stopwatch.StartNew();
            var result = await _engine.DeleteAsync<RespuestaHistoricalDocumentFragmentRecord>(options);
            sw.Stop();

            if (!result.Success)
            {
                _logger.LogWarning(
                    "RespuestaHistoricalDocumentIndex delete fragments failed requestId={RequestId} documentContextId={DocumentContextId} durationMs={DurationMs} errorCode={ErrorCode}",
                    requestId,
                    documentContextId,
                    sw.ElapsedMilliseconds,
                    result.ErrorCode);

                return Failure<int>("Repository", "document_fragment_delete", result.ErrorMessage, requestId);
            }

            var rows = result.TotalRecords.GetValueOrDefault();
            _logger.LogInformation(
                "RespuestaHistoricalDocumentIndex delete fragments requestId={RequestId} documentContextId={DocumentContextId} rows={Rows} durationMs={DurationMs}",
                requestId,
                documentContextId,
                rows,
                sw.ElapsedMilliseconds);

            return new AppResponses<int>
            {
                success = true,
                message = "OK",
                data = rows,
                meta = new AppMeta { Status = "success", RequestId = requestId, Total = rows },
                errors = []
            };
        }

        public async Task<AppResponses<int>> CountFragmentsByDocumentContextIdsAsync(IReadOnlyCollection<long> documentContextIds, string defaultDbAlias, string requestId)
        {
            var ids = documentContextIds
                .Where(x => x > 0)
                .Distinct()
                .Take(1000)
                .ToList();

            if (ids.Count == 0)
            {
                return new AppResponses<int>
                {
                    success = true,
                    message = "Sin documentos",
                    data = 0,
                    meta = new AppMeta { Status = "empty", RequestId = requestId, Total = 0 },
                    errors = []
                };
            }

            var rawConditions = new List<string>
            {
                $"WHERE document_context_id IN ({string.Join(",", ids)})"
            };

            var result = await QueryRecordsAsync<RespuestaHistoricalDocumentFragmentRecord>(
                _engine,
                _logger,
                FragmentTableName,
                defaultDbAlias,
                requestId,
                "document_fragment_count_by_context_ids",
                new Dictionary<string, object>(),
                rawConditions,
                10000);

            if (!result.success)
            {
                return Failure<int>("Repository", "document_fragment_count", result.message, requestId);
            }

            var total = result.data?.Count ?? 0;
            return new AppResponses<int>
            {
                success = true,
                message = "OK",
                data = total,
                meta = new AppMeta { Status = "success", RequestId = requestId, Total = total },
                errors = []
            };
        }

        public async Task<AppResponses<int>> UpdateExtractionAsync(RespuestaHistoricalDocumentIndexRecord record, string defaultDbAlias, string requestId)
        {
            if (record == null)
            {
                return Validation<int>("record", "Registro requerido", requestId);
            }

            if (string.IsNullOrWhiteSpace(record.stable_source_id))
            {
                return Validation<int>("stable_source_id", "StableSourceId requerido", requestId);
            }

            if (string.IsNullOrWhiteSpace(record.extraction_status))
            {
                return Validation<int>("extraction_status", "ExtractionStatus requerido", requestId);
            }

            var values = new Dictionary<string, object?>
            {
                ["content_hash"] = record.content_hash,
                ["extraction_status"] = record.extraction_status,
                ["extraction_error_code"] = record.extraction_error_code,
                ["extraction_error_message"] = record.extraction_error_message,
                ["summary_text"] = record.summary_text,
                ["fragments_json"] = record.fragments_json,
                ["metadata_json"] = record.metadata_json,
                ["page_count"] = record.page_count,
                ["fragment_count"] = record.fragment_count,
                ["last_attempt_at"] = record.last_attempt_at ?? DateTime.UtcNow,
                ["updated_at"] = DateTime.UtcNow,
                ["version"] = record.version <= 0 ? 1 : record.version
            };

            var options = new QueryOptions
            {
                TableName = TableName,
                DefaultAlias = defaultDbAlias,
                Filters = new Dictionary<string, object>
                {
                    ["stable_source_id"] = record.stable_source_id.Trim()
                },
                EnableAudit = true
            };

            var sw = Stopwatch.StartNew();
            var result = await _engine.UpdateAsync(options, values, "document_extraction");
            sw.Stop();

            if (!result.Success)
            {
                _logger.LogWarning(
                    "RespuestaHistoricalDocumentIndex update extraction failed requestId={RequestId} stableSourceId={StableSourceId} status={Status} durationMs={DurationMs} errorCode={ErrorCode}",
                    requestId,
                    record.stable_source_id,
                    record.extraction_status,
                    sw.ElapsedMilliseconds,
                    result.ErrorCode);

                return Failure<int>("Repository", "document_extraction", result.ErrorMessage, requestId);
            }

            var rows = result.TotalRecords.GetValueOrDefault();
            _logger.LogInformation(
                "RespuestaHistoricalDocumentIndex update extraction requestId={RequestId} stableSourceId={StableSourceId} status={Status} rows={Rows} durationMs={DurationMs}",
                requestId,
                record.stable_source_id,
                record.extraction_status,
                rows,
                sw.ElapsedMilliseconds);

            return new AppResponses<int>
            {
                success = true,
                message = rows > 0 ? "OK" : "Sin registros actualizados",
                data = rows,
                meta = new AppMeta { Status = rows > 0 ? "success" : "empty", RequestId = requestId, Total = rows },
                errors = []
            };
        }

        public Task<AppResponses<List<RespuestaHistoricalDocumentIndexRecord>>> GetByStableSourceIdAsync(string stableSourceId, string defaultDbAlias, string requestId)
        {
            if (string.IsNullOrWhiteSpace(stableSourceId))
            {
                return Task.FromResult(Validation<List<RespuestaHistoricalDocumentIndexRecord>>("stableSourceId", "StableSourceId requerido", requestId));
            }

            return QueryRecordsAsync<RespuestaHistoricalDocumentIndexRecord>(
                _engine,
                _logger,
                TableName,
                defaultDbAlias,
                requestId,
                "document_index_get_by_stable_source",
                new Dictionary<string, object> { ["stable_source_id"] = stableSourceId.Trim() });
        }

        public Task<AppResponses<List<RespuestaHistoricalDocumentIndexRecord>>> SearchByIdRespuestaRadicadoAsync(long idRespuestaRadicado, bool includeFailed, string defaultDbAlias, string requestId)
        {
            if (idRespuestaRadicado <= 0)
            {
                return Task.FromResult(Validation<List<RespuestaHistoricalDocumentIndexRecord>>("idRespuestaRadicado", "IdRespuestaRadicado requerido", requestId));
            }

            var rawConditions = includeFailed ? [] : new List<string> { "AND extraction_status <> 'failed'" };
            return QueryRecordsAsync<RespuestaHistoricalDocumentIndexRecord>(
                _engine,
                _logger,
                TableName,
                defaultDbAlias,
                requestId,
                "document_index_search_by_respuesta",
                new Dictionary<string, object> { ["id_respuesta_radicado"] = idRespuestaRadicado },
                rawConditions);
        }

        public Task<AppResponses<List<RespuestaHistoricalDocumentIndexRecord>>> SearchByRangeAsync(
            long desdeIdRespuestaRadicado,
            long hastaIdRespuestaRadicado,
            IReadOnlyCollection<string> statuses,
            int maxRegistros,
            string defaultDbAlias,
            string requestId)
        {
            if (desdeIdRespuestaRadicado <= 0 || hastaIdRespuestaRadicado < desdeIdRespuestaRadicado)
            {
                return Task.FromResult(Validation<List<RespuestaHistoricalDocumentIndexRecord>>("rango", "Rango de respuestas invalido", requestId));
            }

            var rawConditions = new List<string>
            {
                $"WHERE id_respuesta_radicado >= {desdeIdRespuestaRadicado}",
                $"AND id_respuesta_radicado <= {hastaIdRespuestaRadicado}"
            };

            AppendStatusCondition(rawConditions, statuses);

            return QueryRecordsAsync<RespuestaHistoricalDocumentIndexRecord>(
                _engine,
                _logger,
                TableName,
                defaultDbAlias,
                requestId,
                "document_index_search_by_range",
                new Dictionary<string, object>(),
                rawConditions,
                Math.Clamp(maxRegistros, 1, 1000));
        }

        public async Task<AppResponses<List<RespuestaHistoricalDocumentIndexRecord>>> SearchByStableSourceIdsAsync(
            IReadOnlyCollection<string> stableSourceIds,
            string defaultDbAlias,
            string requestId)
        {
            var ids = stableSourceIds
                .Where(x => !string.IsNullOrWhiteSpace(x))
                .Select(x => x.Trim())
                .Distinct(StringComparer.OrdinalIgnoreCase)
                .Take(1000)
                .ToList();

            if (ids.Count == 0)
            {
                return Validation<List<RespuestaHistoricalDocumentIndexRecord>>("stableSourceIds", "StableSourceIds requerido", requestId);
            }

            var rows = new List<RespuestaHistoricalDocumentIndexRecord>();
            foreach (var stableSourceId in ids)
            {
                var item = await GetByStableSourceIdAsync(stableSourceId, defaultDbAlias, requestId);
                if (!item.success)
                {
                    return item;
                }

                rows.AddRange(item.data ?? []);
            }

            return new AppResponses<List<RespuestaHistoricalDocumentIndexRecord>>
            {
                success = true,
                message = rows.Count == 0 ? "Sin resultados" : "OK",
                data = rows,
                meta = new AppMeta { Status = rows.Count == 0 ? "empty" : "success", RequestId = requestId, Total = rows.Count },
                errors = []
            };
        }

        private static void AppendStatusCondition(List<string> rawConditions, IReadOnlyCollection<string> statuses)
        {
            var allowed = new HashSet<string>(StringComparer.OrdinalIgnoreCase)
            {
                "pending",
                "failed",
                "unsupported",
                "pending_ocr",
                "low_quality",
                "ready",
                "skipped",
                "skipped_duplicate"
            };

            var selected = statuses
                .Where(x => allowed.Contains(x))
                .Select(x => $"'{x.ToLowerInvariant()}'")
                .Distinct(StringComparer.OrdinalIgnoreCase)
                .ToList();

            if (selected.Count > 0)
            {
                rawConditions.Add($"AND extraction_status IN ({string.Join(",", selected)})");
            }
        }
    }

    public sealed class RespuestaHistoricalContextEventRepository : IRespuestaHistoricalContextEventRepository
    {
        private const string TableName = "ra_context_history_context_events";
        private readonly IDapperCrudEngine _engine;
        private readonly ILogger<RespuestaHistoricalContextEventRepository> _logger;

        public RespuestaHistoricalContextEventRepository(
            IDapperCrudEngine engine,
            ILogger<RespuestaHistoricalContextEventRepository> logger)
        {
            _engine = engine;
            _logger = logger;
        }

        public Task<AppResponses<int>> InsertAsync(RespuestaHistoricalContextEventRecord record, string defaultDbAlias, string requestId)
        {
            if (record == null)
            {
                return Task.FromResult(Validation<int>("record", "Registro requerido", requestId));
            }

            if (string.IsNullOrWhiteSpace(record.operation_id))
            {
                return Task.FromResult(Validation<int>("operation_id", "OperationId requerido", requestId));
            }

            if (string.IsNullOrWhiteSpace(record.event_type))
            {
                return Task.FromResult(Validation<int>("event_type", "EventType requerido", requestId));
            }

            record.created_at = record.created_at == default ? DateTime.UtcNow : record.created_at;
            return InsertRecordAsync(_engine, _logger, TableName, record, defaultDbAlias, requestId, "context_event");
        }

        public Task<AppResponses<List<RespuestaHistoricalContextEventRecord>>> SearchByOperationAsync(string operationId, string defaultDbAlias, string requestId)
        {
            if (string.IsNullOrWhiteSpace(operationId))
            {
                return Task.FromResult(Validation<List<RespuestaHistoricalContextEventRecord>>("operationId", "OperationId requerido", requestId));
            }

            return QueryRecordsAsync<RespuestaHistoricalContextEventRecord>(
                _engine,
                _logger,
                TableName,
                defaultDbAlias,
                requestId,
                "context_event_search_by_operation",
                new Dictionary<string, object> { ["operation_id"] = operationId.Trim() });
        }

        public Task<AppResponses<List<RespuestaHistoricalContextEventRecord>>> SearchFailedAsync(
            string? errorCode,
            int maxRegistros,
            string defaultDbAlias,
            string requestId)
        {
            var filters = new Dictionary<string, object> { ["event_status"] = "failed" };
            if (!string.IsNullOrWhiteSpace(errorCode))
            {
                filters["error_code"] = errorCode.Trim();
            }

            return QueryRecordsAsync<RespuestaHistoricalContextEventRecord>(
                _engine,
                _logger,
                TableName,
                defaultDbAlias,
                requestId,
                "context_event_search_failed",
                filters,
                rawConditions: null,
                limit: Math.Clamp(maxRegistros, 1, 500));
        }
    }

    public sealed class RespuestaHistoricalIndexOperationRepository : IRespuestaHistoricalIndexOperationRepository
    {
        private const string TableName = "ra_context_history_index_operation";
        private readonly IDapperCrudEngine _engine;
        private readonly ILogger<RespuestaHistoricalIndexOperationRepository> _logger;

        public RespuestaHistoricalIndexOperationRepository(
            IDapperCrudEngine engine,
            ILogger<RespuestaHistoricalIndexOperationRepository> logger)
        {
            _engine = engine;
            _logger = logger;
        }

        public Task<AppResponses<int>> InsertAsync(RespuestaHistoricalIndexOperationRecord record, string defaultDbAlias, string requestId)
        {
            if (record == null)
            {
                return Task.FromResult(Validation<int>("record", "Registro requerido", requestId));
            }

            if (string.IsNullOrWhiteSpace(record.operation_id))
            {
                return Task.FromResult(Validation<int>("operation_id", "OperationId requerido", requestId));
            }

            if (string.IsNullOrWhiteSpace(record.operation_type))
            {
                return Task.FromResult(Validation<int>("operation_type", "OperationType requerido", requestId));
            }

            if (record.force && string.IsNullOrWhiteSpace(record.reason))
            {
                return Task.FromResult(Validation<int>("reason", "Reason requerido cuando force=true", requestId));
            }

            record.created_at = record.created_at == default ? DateTime.UtcNow : record.created_at;
            return InsertRecordAsync(_engine, _logger, TableName, record, defaultDbAlias, requestId, "index_operation");
        }

        public Task<AppResponses<List<RespuestaHistoricalIndexOperationRecord>>> GetByOperationIdAsync(string operationId, string defaultDbAlias, string requestId)
        {
            if (string.IsNullOrWhiteSpace(operationId))
            {
                return Task.FromResult(Validation<List<RespuestaHistoricalIndexOperationRecord>>("operationId", "OperationId requerido", requestId));
            }

            return QueryRecordsAsync<RespuestaHistoricalIndexOperationRecord>(
                _engine,
                _logger,
                TableName,
                defaultDbAlias,
                requestId,
                "index_operation_get_by_operation",
                new Dictionary<string, object> { ["operation_id"] = operationId.Trim() });
        }

        public Task<AppResponses<List<RespuestaHistoricalIndexOperationRecord>>> GetRecentAsync(
            int maxRegistros,
            string defaultDbAlias,
            string requestId)
        {
            return QueryRecordsAsync<RespuestaHistoricalIndexOperationRecord>(
                _engine,
                _logger,
                TableName,
                defaultDbAlias,
                requestId,
                "index_operation_get_recent",
                new Dictionary<string, object>(),
                rawConditions: null,
                limit: Math.Clamp(maxRegistros, 1, 200));
        }
    }

    public sealed class RespuestaHistoricalContextCheckpointRepository : IRespuestaHistoricalContextCheckpointRepository
    {
        private const string TableName = "ra_context_history_context_checkpoint";
        private readonly IDapperCrudEngine _engine;
        private readonly ILogger<RespuestaHistoricalContextCheckpointRepository> _logger;

        public RespuestaHistoricalContextCheckpointRepository(
            IDapperCrudEngine engine,
            ILogger<RespuestaHistoricalContextCheckpointRepository> logger)
        {
            _engine = engine;
            _logger = logger;
        }

        public Task<AppResponses<int>> InsertAsync(RespuestaHistoricalContextCheckpointRecord record, string defaultDbAlias, string requestId)
        {
            if (record == null)
            {
                return Task.FromResult(Validation<int>("record", "Registro requerido", requestId));
            }

            if (string.IsNullOrWhiteSpace(record.process_name))
            {
                return Task.FromResult(Validation<int>("process_name", "ProcessName requerido", requestId));
            }

            if (string.IsNullOrWhiteSpace(record.checkpoint_type))
            {
                return Task.FromResult(Validation<int>("checkpoint_type", "CheckpointType requerido", requestId));
            }

            record.created_at = record.created_at == default ? DateTime.UtcNow : record.created_at;
            return InsertRecordAsync(_engine, _logger, TableName, record, defaultDbAlias, requestId, "context_checkpoint");
        }

        public Task<AppResponses<List<RespuestaHistoricalContextCheckpointRecord>>> GetByProcessAsync(string processName, string checkpointType, string defaultDbAlias, string requestId)
        {
            if (string.IsNullOrWhiteSpace(processName))
            {
                return Task.FromResult(Validation<List<RespuestaHistoricalContextCheckpointRecord>>("processName", "ProcessName requerido", requestId));
            }

            if (string.IsNullOrWhiteSpace(checkpointType))
            {
                return Task.FromResult(Validation<List<RespuestaHistoricalContextCheckpointRecord>>("checkpointType", "CheckpointType requerido", requestId));
            }

            return QueryRecordsAsync<RespuestaHistoricalContextCheckpointRecord>(
                _engine,
                _logger,
                TableName,
                defaultDbAlias,
                requestId,
                "context_checkpoint_get_by_process",
                new Dictionary<string, object>
                {
                    ["process_name"] = processName.Trim(),
                    ["checkpoint_type"] = checkpointType.Trim()
                });
        }

        public Task<AppResponses<List<RespuestaHistoricalContextCheckpointRecord>>> GetRecentAsync(
            int maxRegistros,
            string defaultDbAlias,
            string requestId)
        {
            return QueryRecordsAsync<RespuestaHistoricalContextCheckpointRecord>(
                _engine,
                _logger,
                TableName,
                defaultDbAlias,
                requestId,
                "context_checkpoint_get_recent",
                new Dictionary<string, object>(),
                rawConditions: null,
                limit: Math.Clamp(maxRegistros, 1, 100));
        }
    }

    internal static class RespuestaHistoricalPersistenceRepositoryHelpers
    {
        public static void EnsureAuditDates(RespuestaHistoricalContextIndexRecord record)
        {
            var now = DateTime.UtcNow;
            record.created_at = record.created_at == default ? now : record.created_at;
            record.indexed_at = record.indexed_at == default ? now : record.indexed_at;
        }

        public static void EnsureAuditDates(RespuestaHistoricalDocumentIndexRecord record)
        {
            var now = DateTime.UtcNow;
            record.created_at = record.created_at == default ? now : record.created_at;
            record.indexed_at ??= now;
        }

        public static async Task<AppResponses<int>> InsertRecordAsync<T>(
            IDapperCrudEngine engine,
            ILogger logger,
            string tableName,
            T record,
            string defaultDbAlias,
            string requestId,
            string operationName)
        {
            if (string.IsNullOrWhiteSpace(defaultDbAlias))
            {
                return Validation<int>("defaultDbAlias", "DefaultDbAlias requerido", requestId);
            }

            var sw = Stopwatch.StartNew();
            var options = new QueryOptions
            {
                TableName = tableName,
                DefaultAlias = defaultDbAlias.Trim()
            };

            var result = await engine.InsertAsync(options, record, operationName, true);
            sw.Stop();

            if (!result.Success)
            {
                logger.LogWarning(
                    "RespuestaHistoricalPersistence insert failed operation={Operation} table={Table} requestId={RequestId} alias={Alias} durationMs={DurationMs} errorCode={ErrorCode}",
                    operationName,
                    tableName,
                    requestId,
                    defaultDbAlias.Trim(),
                    sw.ElapsedMilliseconds,
                    result.ErrorCode);

                return Failure<int>("Repository", tableName, result.ErrorMessage, requestId);
            }

            var id = result.Data?.FirstOrDefault() ?? 0;
            logger.LogInformation(
                "RespuestaHistoricalPersistence insert operation={Operation} table={Table} requestId={RequestId} alias={Alias} insertedId={InsertedId} durationMs={DurationMs}",
                operationName,
                tableName,
                requestId,
                defaultDbAlias.Trim(),
                id,
                sw.ElapsedMilliseconds);

            return new AppResponses<int>
            {
                success = true,
                message = "OK",
                data = id,
                meta = new AppMeta { Status = "success", RequestId = requestId },
                errors = []
            };
        }

        public static async Task<AppResponses<List<T>>> QueryRecordsAsync<T>(
            IDapperCrudEngine engine,
            ILogger logger,
            string tableName,
            string defaultDbAlias,
            string requestId,
            string operationName,
            Dictionary<string, object> filters,
            List<string>? rawConditions = null,
            int limit = 500) where T : class
        {
            if (string.IsNullOrWhiteSpace(defaultDbAlias))
            {
                return Validation<List<T>>("defaultDbAlias", "DefaultDbAlias requerido", requestId);
            }

            var sw = Stopwatch.StartNew();
            var options = new QueryOptions
            {
                TableName = tableName,
                DefaultAlias = defaultDbAlias.Trim(),
                Filters = filters,
                RawConditions = rawConditions ?? [],
                Limit = limit
            };

            var result = await engine.GetAllAsync<T>(options);
            sw.Stop();

            if (!result.Success)
            {
                logger.LogWarning(
                    "RespuestaHistoricalPersistence query failed operation={Operation} table={Table} requestId={RequestId} alias={Alias} durationMs={DurationMs} errorCode={ErrorCode}",
                    operationName,
                    tableName,
                    requestId,
                    defaultDbAlias.Trim(),
                    sw.ElapsedMilliseconds,
                    result.ErrorCode);

                return Failure<List<T>>("Repository", tableName, result.ErrorMessage, requestId);
            }

            var rows = result.Data?.ToList() ?? [];
            logger.LogInformation(
                "RespuestaHistoricalPersistence query operation={Operation} table={Table} requestId={RequestId} alias={Alias} rows={Rows} durationMs={DurationMs}",
                operationName,
                tableName,
                requestId,
                defaultDbAlias.Trim(),
                rows.Count,
                sw.ElapsedMilliseconds);

            return new AppResponses<List<T>>
            {
                success = true,
                message = rows.Count == 0 ? "Sin resultados" : "OK",
                data = rows,
                meta = new AppMeta { Status = rows.Count == 0 ? "empty" : "success", RequestId = requestId, Total = rows.Count },
                errors = []
            };
        }

        public static AppResponses<T> Validation<T>(string field, string message, string requestId)
        {
            return new AppResponses<T>
            {
                success = false,
                message = message,
                errors =
                [
                    new AppError
                    {
                        Type = "Validation",
                        Field = field,
                        Message = message
                    }
                ],
                meta = new AppMeta { Status = "validation_error", RequestId = requestId }
            };
        }

        public static AppResponses<T> Failure<T>(string type, string field, string? detail, string requestId)
        {
            var message = string.IsNullOrWhiteSpace(detail) ? "Error de persistencia contexto historico" : detail;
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
