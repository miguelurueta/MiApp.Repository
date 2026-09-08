using MiApp.Models.Models.DocumentProcessing.Office;
using MiApp.Repository.DataAccess;
using static MiApp.Repository.Repositorio.DocumentProcessing.Office.Configuration.OfficeRepositoryFields;

namespace MiApp.Repository.Repositorio.DocumentProcessing.Office.Configuration
{
    public interface IOfficeConfigurationRepository
    {
        Task<OfficeProfileConfig?> GetActiveProfileAsync(
            string defaultDbAlias,
            string fileExtension,
            string? requestedProfileKey = null);

        Task<OfficeEngineConfig?> GetActiveEngineAsync(
            string defaultDbAlias,
            long engineConfigId);
    }

    public interface IOfficeJobRepository
    {
        Task<long> CreatePreparedJobAsync(
            OfficeJob job,
            string defaultDbAlias,
            string usuario);

        Task<long> CreateQueuedJobAsync(
            OfficeJob job,
            string defaultDbAlias,
            string usuario);

        Task<IReadOnlyList<OfficeJob>> ListPendingAsync(
            string defaultDbAlias,
            int maxBatchSize);

        Task<OfficeJob?> GetByIdAsync(
            long officeJobId,
            string defaultDbAlias);

        Task<bool> TryStartAsync(
            OfficeJob job,
            string defaultDbAlias,
            string usuario);

        Task<bool> CompleteAsync(
            OfficeJob job,
            string defaultDbAlias,
            string usuario);

        Task<bool> FailAsync(
            OfficeJob job,
            string defaultDbAlias,
            string usuario);

        Task<bool> ScheduleRetryAsync(
            long officeJobId,
            string reason,
            bool forceRetryReady,
            string defaultDbAlias,
            string usuario);

        Task<bool> CancelAsync(
            long officeJobId,
            string reason,
            string defaultDbAlias,
            string usuario);

        Task<IReadOnlyList<OfficeJob>> QueryOperationalAsync(
            string defaultDbAlias,
            DateTime? dateFrom = null,
            DateTime? dateTo = null,
            string? status = null,
            string? provider = null,
            string? errorCode = null,
            string? operationId = null,
            string? stableSourceId = null);
    }

    public interface IOfficeArtifactRepository
    {
        Task<long> CreateArtifactAsync(
            OfficeArtifact artifact,
            string defaultDbAlias,
            string usuario);

        Task<IReadOnlyList<OfficeArtifact>> ListByJobAsync(
            long officeJobId,
            string defaultDbAlias);
    }

    public interface IOfficeTextChunkRepository
    {
        Task<IReadOnlyList<long>> CreateManyAsync(
            IReadOnlyList<OfficeTextChunk> chunks,
            string defaultDbAlias,
            string usuario);

        Task<IReadOnlyList<OfficeTextChunk>> ListByOfficeJobAsync(
            long officeJobId,
            string defaultDbAlias);

        Task<int> CountByOfficeJobAsync(
            long officeJobId,
            string defaultDbAlias);
    }

    public sealed class OfficeConfigurationRepository : IOfficeConfigurationRepository
    {
        private readonly IDapperCrudEngine _engine;

        public OfficeConfigurationRepository(IDapperCrudEngine engine)
        {
            _engine = engine;
        }

        public async Task<OfficeProfileConfig?> GetActiveProfileAsync(
            string defaultDbAlias,
            string fileExtension,
            string? requestedProfileKey = null)
        {
            if (string.IsNullOrWhiteSpace(defaultDbAlias))
            {
                throw new ArgumentException("DefaultDbAlias requerido", nameof(defaultDbAlias));
            }

            var normalizedExtension = NormalizeExtension(fileExtension);
            var query = new QueryOptions
            {
                TableName = "ra_office_profile_config",
                DefaultAlias = defaultDbAlias,
                Columns =
                [
                    "id AS Id",
                    "profile_key AS ProfileKey",
                    "engine_config_id AS EngineConfigId",
                    "file_extensions AS FileExtensions",
                    "enable_text_extraction AS EnableTextExtraction",
                    "enable_legacy_conversion AS EnableLegacyConversion",
                    "max_chars AS MaxChars",
                    "max_converted_file_bytes AS MaxConvertedFileBytes",
                    "output_document_mode AS OutputDocumentMode",
                    "conversion_failure_action AS ConversionFailureAction",
                    "retry_policy_json AS RetryPolicyJson",
                    "artifact_policy AS ArtifactPolicy",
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
                    new OrderByField { Column = "profile_key", Direction = "ASC" }
                ]
            };

            if (!string.IsNullOrWhiteSpace(requestedProfileKey))
            {
                query.Filters["profile_key"] = requestedProfileKey.Trim();
            }

            var result = await _engine.GetAllAsync<OfficeProfileConfig>(query);
            if (!result.Success)
            {
                throw new InvalidOperationException(result.ErrorMessage);
            }

            return result.Data
                .Where(profile => MatchesExtension(profile.FileExtensions, normalizedExtension))
                .OrderBy(profile => profile.ProfileKey, StringComparer.OrdinalIgnoreCase)
                .FirstOrDefault();
        }

        public async Task<OfficeEngineConfig?> GetActiveEngineAsync(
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
                TableName = "ra_office_engine_config",
                DefaultAlias = defaultDbAlias,
                Columns =
                [
                    "id AS Id",
                    "engine_key AS EngineKey",
                    "provider AS Provider",
                    "display_name AS DisplayName",
                    "supported_extensions AS SupportedExtensions",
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

            var result = await _engine.GetAllAsync<OfficeEngineConfig>(query);
            if (!result.Success)
            {
                throw new InvalidOperationException(result.ErrorMessage);
            }

            return result.Data.FirstOrDefault();
        }

        private static string NormalizeExtension(string fileExtension)
        {
            var normalized = fileExtension?.Trim().ToLowerInvariant() ?? string.Empty;
            return normalized.StartsWith(".", StringComparison.Ordinal) ? normalized[1..] : normalized;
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

    public sealed class OfficeJobRepository : IOfficeJobRepository
    {
        private readonly IDapperCrudEngine _engine;

        public OfficeJobRepository(IDapperCrudEngine engine)
        {
            _engine = engine;
        }

        public Task<long> CreatePreparedJobAsync(
            OfficeJob job,
            string defaultDbAlias,
            string usuario)
        {
            return CreateJobAsync(job, defaultDbAlias, usuario, "prepared");
        }

        public Task<long> CreateQueuedJobAsync(
            OfficeJob job,
            string defaultDbAlias,
            string usuario)
        {
            return CreateJobAsync(job, defaultDbAlias, usuario, "queued");
        }

        public async Task<IReadOnlyList<OfficeJob>> ListPendingAsync(
            string defaultDbAlias,
            int maxBatchSize)
        {
            if (string.IsNullOrWhiteSpace(defaultDbAlias))
            {
                throw new ArgumentException("DefaultDbAlias requerido", nameof(defaultDbAlias));
            }

            var limit = Math.Max(1, maxBatchSize);
            var jobs = new List<OfficeJob>();
            foreach (var status in new[] { "queued", "retry_pending" })
            {
                if (jobs.Count >= limit)
                {
                    break;
                }

                var query = BuildJobQuery(defaultDbAlias);
                query.Filters["status"] = status;
                query.OrderByFields =
                [
                    new OrderByField { Column = "created_at", Direction = "ASC" },
                    new OrderByField { Column = "id", Direction = "ASC" }
                ];
                query.Limit = limit - jobs.Count;

                var result = await _engine.GetAllAsync<OfficeJob>(query);
                if (!result.Success)
                {
                    throw new InvalidOperationException(result.ErrorMessage);
                }

                jobs.AddRange(result.Data);
            }

            return jobs.OrderBy(job => job.CreatedAt).ThenBy(job => job.Id).Take(limit).ToList();
        }

        public async Task<OfficeJob?> GetByIdAsync(
            long officeJobId,
            string defaultDbAlias)
        {
            if (string.IsNullOrWhiteSpace(defaultDbAlias))
            {
                throw new ArgumentException("DefaultDbAlias requerido", nameof(defaultDbAlias));
            }

            if (officeJobId <= 0)
            {
                return null;
            }

            var query = BuildJobQuery(defaultDbAlias);
            query.Filters["id"] = officeJobId;
            query.Limit = 1;

            var result = await _engine.GetAllAsync<OfficeJob>(query);
            if (!result.Success)
            {
                throw new InvalidOperationException(result.ErrorMessage);
            }

            return result.Data.FirstOrDefault();
        }

        public Task<bool> TryStartAsync(
            OfficeJob job,
            string defaultDbAlias,
            string usuario)
        {
            if (job == null)
            {
                throw new ArgumentNullException(nameof(job));
            }

            if (job.Id <= 0 || !IsPendingStatus(job.Status))
            {
                return Task.FromResult(false);
            }

            var options = BuildUpdateOptions(defaultDbAlias, job.Id, job.Status);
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

            return ExecuteUpdateAsync(options, usuario);
        }

        public Task<bool> CompleteAsync(
            OfficeJob job,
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
                ["text_length"] = job.TextLength,
                ["page_count"] = job.PageCount,
                ["error_code"] = null!,
                ["error_message"] = null!,
                ["finished_at"] = job.FinishedAt ?? DateTime.UtcNow,
                ["updated_at"] = DateTime.UtcNow
            };

            return ExecuteUpdateAsync(options, usuario);
        }

        public Task<bool> FailAsync(
            OfficeJob job,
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
                ["error_code"] = string.IsNullOrWhiteSpace(job.ErrorCode) ? "OFFICE_WORKER_FAILED" : job.ErrorCode,
                ["error_message"] = (object?)TrimError(job.ErrorMessage) ?? DBNull.Value,
                ["finished_at"] = job.FinishedAt ?? DateTime.UtcNow,
                ["updated_at"] = DateTime.UtcNow
            };

            return ExecuteUpdateAsync(options, usuario);
        }

        public async Task<bool> ScheduleRetryAsync(
            long officeJobId,
            string reason,
            bool forceRetryReady,
            string defaultDbAlias,
            string usuario)
        {
            if (officeJobId <= 0 || string.IsNullOrWhiteSpace(reason))
            {
                return false;
            }

            var job = await GetByIdAsync(officeJobId, defaultDbAlias);
            if (job == null)
            {
                return false;
            }

            var canRetry = string.Equals(job.Status, "failed", StringComparison.OrdinalIgnoreCase)
                || string.Equals(job.Status, "converter_unavailable", StringComparison.OrdinalIgnoreCase)
                || string.Equals(job.Status, "conversion_failed", StringComparison.OrdinalIgnoreCase)
                || (forceRetryReady && string.Equals(job.Status, "ready", StringComparison.OrdinalIgnoreCase));

            if (!canRetry)
            {
                return false;
            }

            var options = BuildUpdateOptions(defaultDbAlias, officeJobId, job.Status);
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
                ["error_code"] = "OFFICE_RETRY_SCHEDULED",
                ["error_message"] = TrimError(reason) ?? "Retry Office programado.",
                ["updated_at"] = DateTime.UtcNow
            };

            return await ExecuteUpdateAsync(options, usuario);
        }

        public async Task<bool> CancelAsync(
            long officeJobId,
            string reason,
            string defaultDbAlias,
            string usuario)
        {
            if (officeJobId <= 0 || string.IsNullOrWhiteSpace(reason))
            {
                return false;
            }

            var job = await GetByIdAsync(officeJobId, defaultDbAlias);
            if (job == null || !IsPendingStatus(job.Status))
            {
                return false;
            }

            var options = BuildUpdateOptions(defaultDbAlias, officeJobId, job.Status);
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
                ["error_code"] = "OFFICE_JOB_CANCELLED",
                ["error_message"] = TrimError(reason) ?? "Job Office cancelado.",
                ["finished_at"] = DateTime.UtcNow,
                ["updated_at"] = DateTime.UtcNow
            };

            return await ExecuteUpdateAsync(options, usuario);
        }

        public async Task<IReadOnlyList<OfficeJob>> QueryOperationalAsync(
            string defaultDbAlias,
            DateTime? dateFrom = null,
            DateTime? dateTo = null,
            string? status = null,
            string? provider = null,
            string? errorCode = null,
            string? operationId = null,
            string? stableSourceId = null)
        {
            if (string.IsNullOrWhiteSpace(defaultDbAlias))
            {
                throw new ArgumentException("DefaultDbAlias requerido", nameof(defaultDbAlias));
            }

            var query = BuildJobQuery(defaultDbAlias);
            query.OrderByFields =
            [
                new OrderByField { Column = "created_at", Direction = "DESC" },
                new OrderByField { Column = "id", Direction = "DESC" }
            ];

            AddFilter(query, "status", status);
            AddFilter(query, "provider", provider);
            AddFilter(query, "error_code", errorCode);
            AddFilter(query, "operation_id", operationId);
            AddFilter(query, "stable_source_id", stableSourceId);

            var result = await _engine.GetAllAsync<OfficeJob>(query);
            if (!result.Success)
            {
                throw new InvalidOperationException(result.ErrorMessage);
            }

            return result.Data
                .Where(job => !dateFrom.HasValue || job.CreatedAt >= dateFrom.Value)
                .Where(job => !dateTo.HasValue || job.CreatedAt <= dateTo.Value)
                .ToList();
        }

        private async Task<long> CreateJobAsync(
            OfficeJob job,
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

            var fields = new List<CampoParameterRegla>
            {
                Field("operation_id"),
                Field("stable_source_id"),
                Field("input_file_path"),
                Field("provider"),
                Field("status"),
                Field("attempt_count"),
                Field("created_at")
            };

            var values = new Dictionary<string, object>
            {
                ["operation_id"] = job.OperationId,
                ["stable_source_id"] = job.StableSourceId,
                ["input_file_path"] = job.InputFilePath,
                ["provider"] = job.Provider,
                ["status"] = string.IsNullOrWhiteSpace(job.Status) ? defaultStatus : job.Status,
                ["attempt_count"] = job.AttemptCount,
                ["created_at"] = job.CreatedAt == default ? DateTime.UtcNow : job.CreatedAt
            };

            AddOptional(fields, values, "input_file_hash", job.InputFileHash);
            AddOptional(fields, values, "input_file_size_bytes", job.InputFileSizeBytes);
            AddOptional(fields, values, "profile_config_id", job.ProfileConfigId);
            AddOptional(fields, values, "page_count", job.PageCount);
            AddOptional(fields, values, "selected_config_json", job.SelectedConfigJson);

            var options = new QueryOptions
            {
                TableName = "ra_office_job",
                DefaultAlias = defaultDbAlias,
                CampoParameterRegla = fields,
                ReglasValidacionCampo = values
            };

            var result = await _engine.InsertDynamicWithValidationAsync(options, usuario, returnKey: true, keyName: "id");
            if (!result.Success)
            {
                throw new InvalidOperationException(result.ErrorMessage);
            }

            return result.Data.FirstOrDefault();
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
                TableName = "ra_office_job",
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

        private static QueryOptions BuildUpdateOptions(string defaultDbAlias, long officeJobId, string expectedStatus)
        {
            if (string.IsNullOrWhiteSpace(defaultDbAlias))
            {
                throw new ArgumentException("DefaultDbAlias requerido", nameof(defaultDbAlias));
            }

            return new QueryOptions
            {
                TableName = "ra_office_job",
                DefaultAlias = defaultDbAlias,
                Filters = new Dictionary<string, object>
                {
                    ["id"] = officeJobId,
                    ["status"] = expectedStatus
                }
            };
        }

        private static bool IsPendingStatus(string status)
        {
            return string.Equals(status, "queued", StringComparison.OrdinalIgnoreCase)
                || string.Equals(status, "retry_pending", StringComparison.OrdinalIgnoreCase);
        }

        private static void AddFilter(QueryOptions query, string field, string? value)
        {
            if (!string.IsNullOrWhiteSpace(value))
            {
                query.Filters[field] = value.Trim();
            }
        }
    }

    public sealed class OfficeArtifactRepository : IOfficeArtifactRepository
    {
        private readonly IDapperCrudEngine _engine;

        public OfficeArtifactRepository(IDapperCrudEngine engine)
        {
            _engine = engine;
        }

        public async Task<long> CreateArtifactAsync(
            OfficeArtifact artifact,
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

            var fields = new List<CampoParameterRegla>
            {
                Field("office_job_id"),
                Field("artifact_type"),
                Field("artifact_path"),
                Field("retention_policy"),
                Field("created_at")
            };
            var values = new Dictionary<string, object>
            {
                ["office_job_id"] = artifact.OfficeJobId,
                ["artifact_type"] = artifact.ArtifactType,
                ["artifact_path"] = artifact.ArtifactPath,
                ["retention_policy"] = artifact.RetentionPolicy,
                ["created_at"] = artifact.CreatedAt == default ? DateTime.UtcNow : artifact.CreatedAt
            };

            AddOptional(fields, values, "artifact_hash", artifact.ArtifactHash);
            AddOptional(fields, values, "storage_provider", artifact.StorageProvider);
            AddOptional(fields, values, "storage_root_key", artifact.StorageRootKey);
            AddOptional(fields, values, "relative_path", artifact.RelativePath);
            AddOptional(fields, values, "size_bytes", artifact.SizeBytes);
            AddOptional(fields, values, "mime_type", artifact.MimeType);

            var options = new QueryOptions
            {
                TableName = "ra_office_artifact",
                DefaultAlias = defaultDbAlias,
                CampoParameterRegla = fields,
                ReglasValidacionCampo = values
            };
            var result = await _engine.InsertDynamicWithValidationAsync(options, usuario, returnKey: true, keyName: "id");
            if (!result.Success)
            {
                throw new InvalidOperationException(result.ErrorMessage);
            }

            return result.Data.FirstOrDefault();
        }

        public async Task<IReadOnlyList<OfficeArtifact>> ListByJobAsync(
            long officeJobId,
            string defaultDbAlias)
        {
            if (string.IsNullOrWhiteSpace(defaultDbAlias))
            {
                throw new ArgumentException("DefaultDbAlias requerido", nameof(defaultDbAlias));
            }

            if (officeJobId <= 0)
            {
                return Array.Empty<OfficeArtifact>();
            }

            var query = new QueryOptions
            {
                TableName = "ra_office_artifact",
                DefaultAlias = defaultDbAlias,
                Columns =
                [
                    "id AS Id",
                    "office_job_id AS OfficeJobId",
                    "artifact_type AS ArtifactType",
                    "artifact_path AS ArtifactPath",
                    "storage_provider AS StorageProvider",
                    "storage_root_key AS StorageRootKey",
                    "relative_path AS RelativePath",
                    "artifact_hash AS ArtifactHash",
                    "size_bytes AS SizeBytes",
                    "mime_type AS MimeType",
                    "retention_policy AS RetentionPolicy",
                    "created_at AS CreatedAt"
                ],
                Filters = new Dictionary<string, object>
                {
                    ["office_job_id"] = officeJobId
                },
                OrderByFields =
                [
                    new OrderByField { Column = "created_at", Direction = "ASC" },
                    new OrderByField { Column = "id", Direction = "ASC" }
                ]
            };

            var result = await _engine.GetAllAsync<OfficeArtifact>(query);
            if (!result.Success)
            {
                throw new InvalidOperationException(result.ErrorMessage);
            }

            return result.Data.ToList();
        }
    }

    public sealed class OfficeTextChunkRepository : IOfficeTextChunkRepository
    {
        private readonly IDapperCrudEngine _engine;

        public OfficeTextChunkRepository(IDapperCrudEngine engine)
        {
            _engine = engine;
        }

        public async Task<IReadOnlyList<long>> CreateManyAsync(
            IReadOnlyList<OfficeTextChunk> chunks,
            string defaultDbAlias,
            string usuario)
        {
            if (string.IsNullOrWhiteSpace(defaultDbAlias))
            {
                throw new ArgumentException("DefaultDbAlias requerido", nameof(defaultDbAlias));
            }

            if (chunks == null || chunks.Count == 0)
            {
                return Array.Empty<long>();
            }

            var ids = new List<long>(chunks.Count);
            foreach (var chunk in chunks)
            {
                var fields = new List<CampoParameterRegla>
                {
                    Field("office_job_id"),
                    Field("artifact_id"),
                    Field("chunk_index"),
                    Field("chunk_text"),
                    Field("created_at")
                };
                var values = new Dictionary<string, object>
                {
                    ["office_job_id"] = chunk.OfficeJobId,
                    ["artifact_id"] = chunk.ArtifactId,
                    ["chunk_index"] = chunk.ChunkIndex,
                    ["chunk_text"] = chunk.ChunkText,
                    ["created_at"] = chunk.CreatedAt == default ? DateTime.UtcNow : chunk.CreatedAt
                };

                AddOptional(fields, values, "chunk_hash", chunk.ChunkHash);
                AddOptional(fields, values, "char_start", chunk.CharStart);
                AddOptional(fields, values, "char_end", chunk.CharEnd);
                AddOptional(fields, values, "token_count", chunk.TokenCount);
                AddOptional(fields, values, "sheet_name", chunk.SheetName);
                AddOptional(fields, values, "page_number", chunk.PageNumber);

                var options = new QueryOptions
                {
                    TableName = "ra_office_text_chunk",
                    DefaultAlias = defaultDbAlias,
                    CampoParameterRegla = fields,
                    ReglasValidacionCampo = values
                };
                var result = await _engine.InsertDynamicWithValidationAsync(options, usuario, returnKey: true, keyName: "id");
                if (!result.Success)
                {
                    throw new InvalidOperationException(result.ErrorMessage);
                }

                ids.Add(result.Data.FirstOrDefault());
            }

            return ids;
        }

        public async Task<IReadOnlyList<OfficeTextChunk>> ListByOfficeJobAsync(
            long officeJobId,
            string defaultDbAlias)
        {
            if (string.IsNullOrWhiteSpace(defaultDbAlias))
            {
                throw new ArgumentException("DefaultDbAlias requerido", nameof(defaultDbAlias));
            }

            if (officeJobId <= 0)
            {
                return Array.Empty<OfficeTextChunk>();
            }

            var query = BuildChunkQuery(defaultDbAlias, officeJobId);
            var result = await _engine.GetAllAsync<OfficeTextChunk>(query);
            if (!result.Success)
            {
                throw new InvalidOperationException(result.ErrorMessage);
            }

            return result.Data.ToList();
        }

        public async Task<int> CountByOfficeJobAsync(
            long officeJobId,
            string defaultDbAlias)
        {
            if (string.IsNullOrWhiteSpace(defaultDbAlias))
            {
                throw new ArgumentException("DefaultDbAlias requerido", nameof(defaultDbAlias));
            }

            if (officeJobId <= 0)
            {
                return 0;
            }

            var query = new QueryOptions
            {
                TableName = "ra_office_text_chunk",
                DefaultAlias = defaultDbAlias,
                RawSelect = "COUNT(1) AS TotalRecords",
                Filters = new Dictionary<string, object>
                {
                    ["office_job_id"] = officeJobId
                }
            };
            var result = await _engine.GetAllAsync<OfficeTextChunkCountRow>(query);
            if (!result.Success)
            {
                throw new InvalidOperationException(result.ErrorMessage);
            }

            return result.Data.FirstOrDefault()?.TotalRecords ?? 0;
        }

        private static QueryOptions BuildChunkQuery(string defaultDbAlias, long officeJobId)
        {
            return new QueryOptions
            {
                TableName = "ra_office_text_chunk",
                DefaultAlias = defaultDbAlias,
                Columns =
                [
                    "id AS Id",
                    "office_job_id AS OfficeJobId",
                    "artifact_id AS ArtifactId",
                    "chunk_index AS ChunkIndex",
                    "chunk_text AS ChunkText",
                    "chunk_hash AS ChunkHash",
                    "char_start AS CharStart",
                    "char_end AS CharEnd",
                    "token_count AS TokenCount",
                    "sheet_name AS SheetName",
                    "page_number AS PageNumber",
                    "created_at AS CreatedAt"
                ],
                Filters = new Dictionary<string, object>
                {
                    ["office_job_id"] = officeJobId
                },
                OrderByFields =
                [
                    new OrderByField { Column = "chunk_index", Direction = "ASC" },
                    new OrderByField { Column = "id", Direction = "ASC" }
                ]
            };
        }

        private sealed class OfficeTextChunkCountRow
        {
            public int TotalRecords { get; set; }
        }
    }

    internal static class OfficeRepositoryFields
    {
        public static void AddOptional(
            ICollection<CampoParameterRegla> fields,
            IDictionary<string, object> values,
            string name,
            object? value)
        {
            if (value == null)
            {
                return;
            }

            fields.Add(Field(name));
            values[name] = value;
        }

        public static CampoParameterRegla Field(string name)
        {
            return new CampoParameterRegla
            {
                Nombre = name,
                CampoTipo = new CampoTipo { Tipo = "object" }
            };
        }

        public static string? TrimError(string? value)
        {
            if (string.IsNullOrWhiteSpace(value))
            {
                return null;
            }

            var trimmed = value.Trim();
            return trimmed.Length <= 512 ? trimmed : trimmed[..512];
        }
    }
}
