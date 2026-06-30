using MiApp.Models.Models.DocumentProcessing.Ocr;
using MiApp.Repository.DataAccess;

namespace MiApp.Repository.Repositorio.DocumentProcessing.Ocr.Configuration
{
    public interface IOcrConfigurationRepository
    {
        Task<OcrProfileConfig?> GetActiveProfileAsync(
            string defaultDbAlias,
            string sourceKind,
            string fileExtension,
            string? requestedProfileKey = null);

        Task<OcrEngineConfig?> GetActiveEngineAsync(
            string defaultDbAlias,
            long engineConfigId);
    }

    public interface IOcrJobRepository
    {
        Task<long> CreatePreparedJobAsync(
            OcrJob job,
            string defaultDbAlias,
            string usuario);

        Task<long> CreateQueuedJobAsync(
            OcrJob job,
            string defaultDbAlias,
            string usuario);

        Task<IReadOnlyList<OcrJob>> ListPendingAsync(
            string defaultDbAlias,
            int maxBatchSize);

        Task<bool> TryStartAsync(
            OcrJob job,
            string defaultDbAlias,
            string usuario);

        Task<bool> CompleteAsync(
            OcrJob job,
            string defaultDbAlias,
            string usuario);

        Task<bool> FailAsync(
            OcrJob job,
            string defaultDbAlias,
            string usuario);

        Task<bool> ScheduleRetryAsync(
            long ocrJobId,
            string reason,
            bool forceRetryReady,
            string defaultDbAlias,
            string usuario);

        Task<bool> CancelAsync(
            long ocrJobId,
            string reason,
            string defaultDbAlias,
            string usuario);

        Task<IReadOnlyList<OcrJob>> QueryOperationalAsync(
            string defaultDbAlias,
            DateTime? dateFrom,
            DateTime? dateTo,
            string? status,
            string? provider,
            string? profileKey,
            string? errorCode,
            string? operationId,
            string? stableSourceId);
    }

    public interface IOcrArtifactRepository
    {
        Task<long> CreateArtifactAsync(
            OcrArtifact artifact,
            string defaultDbAlias,
            string usuario);
        Task<IReadOnlyList<OcrArtifact>> ListByJobAsync(
            long ocrJobId,
            string defaultDbAlias);
    }

    public sealed class OcrConfigurationRepository : IOcrConfigurationRepository
    {
        private readonly IDapperCrudEngine _engine;

        public OcrConfigurationRepository(IDapperCrudEngine engine)
        {
            _engine = engine;
        }

        public async Task<OcrProfileConfig?> GetActiveProfileAsync(
            string defaultDbAlias,
            string sourceKind,
            string fileExtension,
            string? requestedProfileKey = null)
        {
            if (string.IsNullOrWhiteSpace(defaultDbAlias))
            {
                throw new ArgumentException("DefaultDbAlias requerido", nameof(defaultDbAlias));
            }

            var normalizedSourceKind = NormalizeSourceKind(sourceKind);
            var normalizedExtension = NormalizeExtension(fileExtension);

            var query = new QueryOptions
            {
                TableName = "ra_ocr_profile_config",
                DefaultAlias = defaultDbAlias,
                Columns =
                [
                    "id AS Id",
                    "profile_key AS ProfileKey",
                    "engine_config_id AS EngineConfigId",
                    "source_kind AS SourceKind",
                    "file_extensions AS FileExtensions",
                    "force_ocr AS ForceOcr",
                    "redo_ocr AS RedoOcr",
                    "skip_text AS SkipText",
                    "deskew AS Deskew",
                    "optimize_level AS OptimizeLevel",
                    "min_text_length AS MinTextLength",
                    "min_mean_confidence AS MinMeanConfidence",
                    "max_file_bytes AS MaxFileBytes",
                    "max_pages AS MaxPages",
                    "output_pdf_mode AS OutputPdfMode",
                    "pdfa_version AS PdfaVersion",
                    "validate_pdfa AS ValidatePdfa",
                    "pdfa_failure_action AS PdfaFailureAction",
                    "retry_policy_json AS RetryPolicyJson",
                    "is_active AS IsActive",
                    "created_at AS CreatedAt",
                    "updated_at AS UpdatedAt"
                ],
                Filters = new Dictionary<string, object>
                {
                    ["is_active"] = 1
                },
                OrderByFields =
                [
                    new OrderByField { Column = "source_kind", Direction = "DESC" },
                    new OrderByField { Column = "profile_key", Direction = "ASC" }
                ]
            };

            if (!string.IsNullOrWhiteSpace(requestedProfileKey))
            {
                query.Filters["profile_key"] = requestedProfileKey.Trim();
            }

            var result = await _engine.GetAllAsync<OcrProfileConfig>(query);
            if (!result.Success)
            {
                throw new InvalidOperationException(result.ErrorMessage);
            }

            return result.Data
                .Where(profile => MatchesSourceKind(profile.SourceKind, normalizedSourceKind))
                .Where(profile => MatchesExtension(profile.FileExtensions, normalizedExtension))
                .OrderByDescending(profile => string.Equals(profile.SourceKind, normalizedSourceKind, StringComparison.OrdinalIgnoreCase))
                .ThenBy(profile => profile.ProfileKey, StringComparer.OrdinalIgnoreCase)
                .FirstOrDefault();
        }

        public async Task<OcrEngineConfig?> GetActiveEngineAsync(
            string defaultDbAlias,
            long engineConfigId)
        {
            if (string.IsNullOrWhiteSpace(defaultDbAlias))
            {
                throw new ArgumentException("DefaultDbAlias requerido", nameof(defaultDbAlias));
            }

            if (engineConfigId <= 0)
            {
                return null;
            }

            var query = new QueryOptions
            {
                TableName = "ra_ocr_engine_config",
                DefaultAlias = defaultDbAlias,
                Columns =
                [
                    "id AS Id",
                    "engine_key AS EngineKey",
                    "provider AS Provider",
                    "display_name AS DisplayName",
                    "languages AS Languages",
                    "timeout_seconds AS TimeoutSeconds",
                    "max_parallel_jobs AS MaxParallelJobs",
                    "executable_config_json AS ExecutableConfigJson",
                    "is_active AS IsActive",
                    "created_at AS CreatedAt",
                    "updated_at AS UpdatedAt"
                ],
                Filters = new Dictionary<string, object>
                {
                    ["id"] = engineConfigId,
                    ["is_active"] = 1
                },
                Limit = 1
            };

            var result = await _engine.GetAllAsync<OcrEngineConfig>(query);
            if (!result.Success)
            {
                throw new InvalidOperationException(result.ErrorMessage);
            }

            return result.Data.FirstOrDefault();
        }

        private static string NormalizeSourceKind(string sourceKind)
        {
            return string.IsNullOrWhiteSpace(sourceKind)
                ? "generic"
                : sourceKind.Trim().ToLowerInvariant();
        }

        private static string NormalizeExtension(string fileExtension)
        {
            var normalized = fileExtension?.Trim().ToLowerInvariant() ?? string.Empty;
            return normalized.StartsWith(".", StringComparison.Ordinal)
                ? normalized[1..]
                : normalized;
        }

        private static bool MatchesSourceKind(string profileSourceKind, string requestedSourceKind)
        {
            return string.Equals(profileSourceKind, requestedSourceKind, StringComparison.OrdinalIgnoreCase)
                || string.Equals(profileSourceKind, "generic", StringComparison.OrdinalIgnoreCase);
        }

        private static bool MatchesExtension(string profileExtensions, string requestedExtension)
        {
            if (string.IsNullOrWhiteSpace(profileExtensions) || profileExtensions.Trim() == "*")
            {
                return true;
            }

            return profileExtensions
                .Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
                .Select(NormalizeExtension)
                .Any(extension => string.Equals(extension, requestedExtension, StringComparison.OrdinalIgnoreCase));
        }
    }

    public sealed class OcrJobRepository : IOcrJobRepository
    {
        private readonly IDapperCrudEngine _engine;

        public OcrJobRepository(IDapperCrudEngine engine)
        {
            _engine = engine;
        }

        public async Task<long> CreatePreparedJobAsync(
            OcrJob job,
            string defaultDbAlias,
            string usuario)
        {
            return await CreateJobAsync(job, defaultDbAlias, usuario, "prepared");
        }

        public async Task<long> CreateQueuedJobAsync(
            OcrJob job,
            string defaultDbAlias,
            string usuario)
        {
            return await CreateJobAsync(job, defaultDbAlias, usuario, "queued");
        }

        public async Task<IReadOnlyList<OcrJob>> ListPendingAsync(
            string defaultDbAlias,
            int maxBatchSize)
        {
            if (string.IsNullOrWhiteSpace(defaultDbAlias))
            {
                throw new ArgumentException("DefaultDbAlias requerido", nameof(defaultDbAlias));
            }

            var query = BuildJobQuery(defaultDbAlias);
            query.MultiValueFilters["status"] = new List<object> { "queued", "retry_pending" };
            query.OrderByFields =
            [
                new OrderByField { Column = "created_at", Direction = "ASC" },
                new OrderByField { Column = "id", Direction = "ASC" }
            ];
            query.Limit = Math.Max(1, maxBatchSize);

            var result = await _engine.GetAllAsync<OcrJob>(query);
            if (!result.Success)
            {
                throw new InvalidOperationException(result.ErrorMessage);
            }

            return result.Data.ToList();
        }

        public async Task<bool> TryStartAsync(
            OcrJob job,
            string defaultDbAlias,
            string usuario)
        {
            if (job == null)
            {
                throw new ArgumentNullException(nameof(job));
            }

            if (job.Id <= 0)
            {
                return false;
            }

            if (string.Equals(job.Status, "retry_pending", StringComparison.OrdinalIgnoreCase))
            {
                return await TryStartWithExpectedStatusAsync(job, defaultDbAlias, usuario, "retry_pending");
            }

            return await TryStartWithExpectedStatusAsync(job, defaultDbAlias, usuario, "queued");
        }

        public async Task<bool> CompleteAsync(
            OcrJob job,
            string defaultDbAlias,
            string usuario)
        {
            if (job == null)
            {
                throw new ArgumentNullException(nameof(job));
            }

            var options = BuildUpdateOptions(defaultDbAlias, job.Id, "processing");
            options.CampoParameterRegla =
            [
                Field("status"),
                Field("mean_confidence"),
                Field("text_length"),
                Field("page_count"),
                Field("error_code"),
                Field("error_message"),
                Field("finished_at"),
                Field("updated_at")
            ];
            options.ReglasValidacionCampo = new Dictionary<string, object>
            {
                ["status"] = string.IsNullOrWhiteSpace(job.Status) ? "ready" : job.Status,
                ["mean_confidence"] = (object?)job.MeanConfidence ?? DBNull.Value,
                ["text_length"] = (object?)job.TextLength ?? DBNull.Value,
                ["page_count"] = (object?)job.PageCount ?? DBNull.Value,
                ["error_code"] = DBNull.Value,
                ["error_message"] = DBNull.Value,
                ["finished_at"] = job.FinishedAt ?? DateTime.UtcNow,
                ["updated_at"] = DateTime.UtcNow
            };

            return await ExecuteUpdateAsync(options, usuario);
        }

        public async Task<bool> FailAsync(
            OcrJob job,
            string defaultDbAlias,
            string usuario)
        {
            if (job == null)
            {
                throw new ArgumentNullException(nameof(job));
            }

            var options = BuildUpdateOptions(defaultDbAlias, job.Id, "processing");
            options.CampoParameterRegla =
            [
                Field("status"),
                Field("error_code"),
                Field("error_message"),
                Field("finished_at"),
                Field("updated_at")
            ];
            options.ReglasValidacionCampo = new Dictionary<string, object>
            {
                ["status"] = string.IsNullOrWhiteSpace(job.Status) ? "failed" : job.Status,
                ["error_code"] = string.IsNullOrWhiteSpace(job.ErrorCode) ? "OCR_WORKER_FAILED" : job.ErrorCode,
                ["error_message"] = (object?)TrimError(job.ErrorMessage) ?? DBNull.Value,
                ["finished_at"] = job.FinishedAt ?? DateTime.UtcNow,
                ["updated_at"] = DateTime.UtcNow
            };

            return await ExecuteUpdateAsync(options, usuario);
        }

        public async Task<bool> ScheduleRetryAsync(
            long ocrJobId,
            string reason,
            bool forceRetryReady,
            string defaultDbAlias,
            string usuario)
        {
            if (await TransitionFinalToRetryAsync(ocrJobId, reason, defaultDbAlias, usuario, "failed"))
            {
                return true;
            }

            if (await TransitionFinalToRetryAsync(ocrJobId, reason, defaultDbAlias, usuario, "low_quality"))
            {
                return true;
            }

            return forceRetryReady
                && await TransitionFinalToRetryAsync(ocrJobId, reason, defaultDbAlias, usuario, "ready");
        }

        public async Task<bool> CancelAsync(
            long ocrJobId,
            string reason,
            string defaultDbAlias,
            string usuario)
        {
            if (ocrJobId <= 0)
            {
                return false;
            }

            if (await TryCancelFromStatusAsync(ocrJobId, reason, defaultDbAlias, usuario, "queued"))
            {
                return true;
            }

            return await TryCancelFromStatusAsync(ocrJobId, reason, defaultDbAlias, usuario, "retry_pending");
        }

        public async Task<IReadOnlyList<OcrJob>> QueryOperationalAsync(
            string defaultDbAlias,
            DateTime? dateFrom,
            DateTime? dateTo,
            string? status,
            string? provider,
            string? profileKey,
            string? errorCode,
            string? operationId,
            string? stableSourceId)
        {
            if (string.IsNullOrWhiteSpace(defaultDbAlias))
            {
                throw new ArgumentException("DefaultDbAlias requerido", nameof(defaultDbAlias));
            }

            var query = BuildJobQuery(defaultDbAlias);
            AddFilter(query, "status", status);
            AddFilter(query, "provider", provider);
            AddFilter(query, "error_code", errorCode);
            AddFilter(query, "operation_id", operationId);
            AddFilter(query, "stable_source_id", stableSourceId);

            if (!string.IsNullOrWhiteSpace(profileKey))
            {
                query.AdvancedFilters.Add(new AdvancedFilterCondition
                {
                    Column = "selected_config_json",
                    Operators = "LIKE",
                    Value = $"%\"ProfileKey\":\"{profileKey.Trim()}\"%"
                });
            }

            if (dateFrom.HasValue)
            {
                query.AdvancedFilters.Add(new AdvancedFilterCondition
                {
                    Column = "created_at",
                    Operators = ">=",
                    Value = dateFrom.Value
                });
            }

            if (dateTo.HasValue)
            {
                query.AdvancedFilters.Add(new AdvancedFilterCondition
                {
                    Column = "created_at",
                    Operators = "<=",
                    Value = dateTo.Value
                });
            }

            query.OrderByFields =
            [
                new OrderByField { Column = "created_at", Direction = "DESC" },
                new OrderByField { Column = "id", Direction = "DESC" }
            ];

            var result = await _engine.GetAllAsync<OcrJob>(query);
            if (!result.Success)
            {
                throw new InvalidOperationException(result.ErrorMessage);
            }

            return result.Data.ToList();
        }

        private async Task<long> CreateJobAsync(
            OcrJob job,
            string defaultDbAlias,
            string usuario,
            string defaultStatus)
        {
            if (string.IsNullOrWhiteSpace(defaultDbAlias))
            {
                throw new ArgumentException("DefaultDbAlias requerido", nameof(defaultDbAlias));
            }

            if (job == null)
            {
                throw new ArgumentNullException(nameof(job));
            }

            var options = new QueryOptions
            {
                TableName = "ra_ocr_job",
                DefaultAlias = defaultDbAlias,
                CampoParameterRegla =
                [
                    Field("operation_id"),
                    Field("stable_source_id"),
                    Field("input_file_path"),
                    Field("input_file_hash"),
                    Field("input_file_size_bytes"),
                    Field("profile_config_id"),
                    Field("provider"),
                    Field("status"),
                    Field("page_count"),
                    Field("attempt_count"),
                    Field("selected_config_json"),
                    Field("created_at")
                ],
                ReglasValidacionCampo = new Dictionary<string, object>
                {
                    ["operation_id"] = job.OperationId,
                    ["stable_source_id"] = job.StableSourceId,
                    ["input_file_path"] = job.InputFilePath,
                    ["input_file_hash"] = (object?)job.InputFileHash ?? DBNull.Value,
                    ["input_file_size_bytes"] = (object?)job.InputFileSizeBytes ?? DBNull.Value,
                    ["profile_config_id"] = (object?)job.ProfileConfigId ?? DBNull.Value,
                    ["provider"] = job.Provider,
                    ["status"] = string.IsNullOrWhiteSpace(job.Status) ? defaultStatus : job.Status,
                    ["page_count"] = (object?)job.PageCount ?? DBNull.Value,
                    ["attempt_count"] = job.AttemptCount,
                    ["selected_config_json"] = (object?)job.SelectedConfigJson ?? DBNull.Value,
                    ["created_at"] = job.CreatedAt == default ? DateTime.UtcNow : job.CreatedAt
                }
            };

            var result = await _engine.InsertDynamicWithValidationAsync(options, usuario, returnKey: true, keyName: "id");
            if (!result.Success)
            {
                throw new InvalidOperationException(result.ErrorMessage);
            }

            return result.Data.FirstOrDefault();
        }

        private async Task<bool> TryStartWithExpectedStatusAsync(
            OcrJob job,
            string defaultDbAlias,
            string usuario,
            string expectedStatus)
        {
            var options = BuildUpdateOptions(defaultDbAlias, job.Id, expectedStatus);
            options.CampoParameterRegla =
            [
                Field("status"),
                Field("started_at"),
                Field("attempt_count"),
                Field("updated_at")
            ];
            options.ReglasValidacionCampo = new Dictionary<string, object>
            {
                ["status"] = "processing",
                ["started_at"] = DateTime.UtcNow,
                ["attempt_count"] = job.AttemptCount + 1,
                ["updated_at"] = DateTime.UtcNow
            };

            return await ExecuteUpdateAsync(options, usuario);
        }

        private async Task<bool> TransitionFinalToRetryAsync(
            long ocrJobId,
            string reason,
            string defaultDbAlias,
            string usuario,
            string expectedStatus)
        {
            if (ocrJobId <= 0)
            {
                return false;
            }

            var options = BuildUpdateOptions(defaultDbAlias, ocrJobId, expectedStatus);
            options.CampoParameterRegla =
            [
                Field("status"),
                Field("error_code"),
                Field("error_message"),
                Field("updated_at")
            ];
            options.ReglasValidacionCampo = new Dictionary<string, object>
            {
                ["status"] = "retry_pending",
                ["error_code"] = "OCR_RETRY_REQUESTED",
                ["error_message"] = TrimError(reason) ?? "Retry solicitado.",
                ["updated_at"] = DateTime.UtcNow
            };

            return await ExecuteUpdateAsync(options, usuario);
        }

        private async Task<bool> TryCancelFromStatusAsync(
            long ocrJobId,
            string reason,
            string defaultDbAlias,
            string usuario,
            string expectedStatus)
        {
            var options = BuildUpdateOptions(defaultDbAlias, ocrJobId, expectedStatus);
            options.CampoParameterRegla =
            [
                Field("status"),
                Field("error_code"),
                Field("error_message"),
                Field("finished_at"),
                Field("updated_at")
            ];
            options.ReglasValidacionCampo = new Dictionary<string, object>
            {
                ["status"] = "cancelled",
                ["error_code"] = "OCR_JOB_CANCELLED",
                ["error_message"] = TrimError(reason) ?? "Job OCR cancelado.",
                ["finished_at"] = DateTime.UtcNow,
                ["updated_at"] = DateTime.UtcNow
            };

            return await ExecuteUpdateAsync(options, usuario);
        }

        private async Task<bool> ExecuteUpdateAsync(QueryOptions options, string usuario)
        {
            var result = await _engine.UpdateDynamicWithValidationAsync(options, usuario);
            if (!result.Success)
            {
                throw new InvalidOperationException(result.ErrorMessage);
            }

            return result.TotalRecords > 0 && result.Data.FirstOrDefault();
        }

        private static QueryOptions BuildJobQuery(string defaultDbAlias)
        {
            return new QueryOptions
            {
                TableName = "ra_ocr_job",
                DefaultAlias = defaultDbAlias,
                Columns =
                [
                    "id AS Id",
                    "operation_id AS OperationId",
                    "stable_source_id AS StableSourceId",
                    "input_file_path AS InputFilePath",
                    "input_file_hash AS InputFileHash",
                    "input_file_size_bytes AS InputFileSizeBytes",
                    "profile_config_id AS ProfileConfigId",
                    "provider AS Provider",
                    "status AS Status",
                    "mean_confidence AS MeanConfidence",
                    "text_length AS TextLength",
                    "page_count AS PageCount",
                    "attempt_count AS AttemptCount",
                    "error_code AS ErrorCode",
                    "error_message AS ErrorMessage",
                    "selected_config_json AS SelectedConfigJson",
                    "started_at AS StartedAt",
                    "finished_at AS FinishedAt",
                    "created_at AS CreatedAt",
                    "updated_at AS UpdatedAt"
                ]
            };
        }

        private static QueryOptions BuildUpdateOptions(
            string defaultDbAlias,
            long ocrJobId,
            string expectedStatus)
        {
            if (string.IsNullOrWhiteSpace(defaultDbAlias))
            {
                throw new ArgumentException("DefaultDbAlias requerido", nameof(defaultDbAlias));
            }

            return new QueryOptions
            {
                TableName = "ra_ocr_job",
                DefaultAlias = defaultDbAlias,
                Filters = new Dictionary<string, object>
                {
                    ["id"] = ocrJobId,
                    ["status"] = expectedStatus
                }
            };
        }

        private static void AddFilter(QueryOptions query, string column, string? value)
        {
            if (!string.IsNullOrWhiteSpace(value))
            {
                query.Filters[column] = value.Trim();
            }
        }

        private static string? TrimError(string? value)
        {
            if (string.IsNullOrWhiteSpace(value))
            {
                return null;
            }

            var trimmed = value.Trim();
            return trimmed.Length <= 512 ? trimmed : trimmed[..512];
        }

        private static CampoParameterRegla Field(string name)
        {
            return new CampoParameterRegla
            {
                Nombre = name,
                CampoTipo = new CampoTipo { Tipo = "object" }
            };
        }
    }

    public sealed class OcrArtifactRepository : IOcrArtifactRepository
    {
        private readonly IDapperCrudEngine _engine;

        public OcrArtifactRepository(IDapperCrudEngine engine)
        {
            _engine = engine;
        }

        public async Task<long> CreateArtifactAsync(
            OcrArtifact artifact,
            string defaultDbAlias,
            string usuario)
        {
            if (string.IsNullOrWhiteSpace(defaultDbAlias))
            {
                throw new ArgumentException("DefaultDbAlias requerido", nameof(defaultDbAlias));
            }

            if (artifact == null)
            {
                throw new ArgumentNullException(nameof(artifact));
            }

            var options = new QueryOptions
            {
                TableName = "ra_ocr_artifact",
                DefaultAlias = defaultDbAlias,
                CampoParameterRegla =
                [
                    Field("ocr_job_id"),
                    Field("artifact_type"),
                    Field("artifact_path"),
                    Field("artifact_hash"),
                    Field("size_bytes"),
                    Field("mime_type"),
                    Field("retention_policy"),
                    Field("created_at")
                ],
                ReglasValidacionCampo = new Dictionary<string, object>
                {
                    ["ocr_job_id"] = artifact.OcrJobId,
                    ["artifact_type"] = artifact.ArtifactType,
                    ["artifact_path"] = artifact.ArtifactPath,
                    ["artifact_hash"] = (object?)artifact.ArtifactHash ?? DBNull.Value,
                    ["size_bytes"] = (object?)artifact.SizeBytes ?? DBNull.Value,
                    ["mime_type"] = (object?)artifact.MimeType ?? DBNull.Value,
                    ["retention_policy"] = artifact.RetentionPolicy,
                    ["created_at"] = artifact.CreatedAt == default ? DateTime.UtcNow : artifact.CreatedAt
                }
            };

            var result = await _engine.InsertDynamicWithValidationAsync(options, usuario, returnKey: true, keyName: "id");
            if (!result.Success)
            {
                throw new InvalidOperationException(result.ErrorMessage);
            }

            return result.Data.FirstOrDefault();
        }

        public async Task<IReadOnlyList<OcrArtifact>> ListByJobAsync(
            long ocrJobId,
            string defaultDbAlias)
        {
            if (string.IsNullOrWhiteSpace(defaultDbAlias))
            {
                throw new ArgumentException("DefaultDbAlias requerido", nameof(defaultDbAlias));
            }

            if (ocrJobId <= 0)
            {
                return Array.Empty<OcrArtifact>();
            }

            var query = new QueryOptions
            {
                TableName = "ra_ocr_artifact",
                DefaultAlias = defaultDbAlias,
                Columns =
                [
                    "id AS Id",
                    "ocr_job_id AS OcrJobId",
                    "artifact_type AS ArtifactType",
                    "artifact_path AS ArtifactPath",
                    "artifact_hash AS ArtifactHash",
                    "size_bytes AS SizeBytes",
                    "mime_type AS MimeType",
                    "retention_policy AS RetentionPolicy",
                    "created_at AS CreatedAt"
                ],
                Filters = new Dictionary<string, object>
                {
                    ["ocr_job_id"] = ocrJobId
                },
                OrderByFields =
                [
                    new OrderByField { Column = "created_at", Direction = "ASC" },
                    new OrderByField { Column = "id", Direction = "ASC" }
                ]
            };

            var result = await _engine.GetAllAsync<OcrArtifact>(query);
            if (!result.Success)
            {
                throw new InvalidOperationException(result.ErrorMessage);
            }

            return result.Data.ToList();
        }

        private static CampoParameterRegla Field(string name)
        {
            return new CampoParameterRegla
            {
                Nombre = name,
                CampoTipo = new CampoTipo { Tipo = "object" }
            };
        }
    }
}
