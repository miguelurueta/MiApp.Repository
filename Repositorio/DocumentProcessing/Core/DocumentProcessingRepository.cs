using MiApp.Models.Models.DocumentProcessing.Core;
using MiApp.Repository.DataAccess;
using MiApp.Repository.Repositorio.DataAccess;
using MiApp.Models.Models.DocumentProcessing.IntegracionAlmacenamientoContextoSolicitud;

namespace MiApp.Repository.Repositorio.DocumentProcessing.Core
{
    public interface IDocumentProcessingRepository
    {
        Task<long> CreateJobAsync(DocumentProcessingJob job, string defaultDbAlias, string usuario);
        Task<DocumentProcessingJob?> GetJobAsync(long jobId, string defaultDbAlias);
        Task<DocumentProcessingJob?> GetJobByProcessorAsync(string processorType, long processorJobId, string defaultDbAlias);
        Task<bool> AttachProcessorAsync(long jobId, string processorType, long? processorJobId, string status, string defaultDbAlias, string usuario);
        Task<bool> CompleteJobAsync(DocumentProcessingJob job, string defaultDbAlias, string usuario);
        Task<bool> FailJobAsync(long jobId, string status, string errorCode, string errorMessage, string defaultDbAlias, string usuario);
        Task<long> CreateArtifactAsync(DocumentProcessingArtifact artifact, string defaultDbAlias, string usuario);
        Task<IReadOnlyList<DocumentProcessingArtifact>> ListArtifactsAsync(long jobId, string defaultDbAlias);
        Task<long> CreateEventAsync(DocumentProcessingEvent documentEvent, string defaultDbAlias, string usuario);
    }

    public sealed class DocumentProcessingRepository : IDocumentProcessingRepository
    {
        private readonly IDapperCrudEngine _engine;
        private readonly IDbConnectionFactory? _connections;

        public DocumentProcessingRepository(IDapperCrudEngine engine, IDbConnectionFactory? connections = null)
        {
            _engine = engine;
            _connections = connections;
        }

        public async Task<long> CreateJobAsync(DocumentProcessingJob job, string defaultDbAlias, string usuario)
        {
            ValidateAlias(defaultDbAlias);
            ArgumentNullException.ThrowIfNull(job);

            var fields = new List<CampoParameterRegla>
            {
                Field("operation_id"),
                Field("source_type"),
                Field("stable_source_id"),
                Field("input_file_path"),
                Field("file_extension"),
                Field("processor_type"),
                Field("status"),
                Field("priority"),
                Field("created_at")
            };
            var values = new Dictionary<string, object>
            {
                ["operation_id"] = job.OperationId,
                ["source_type"] = job.SourceType,
                ["stable_source_id"] = job.StableSourceId,
                ["input_file_path"] = job.InputFilePath,
                ["file_extension"] = job.FileExtension,
                ["processor_type"] = job.ProcessorType,
                ["status"] = job.Status,
                ["priority"] = string.IsNullOrWhiteSpace(job.Priority) ? "normal" : job.Priority,
                ["created_at"] = job.CreatedAt == default ? DateTime.UtcNow : job.CreatedAt
            };
            AddOptional(fields, values, "ruta_temporal_id", job.RutaTemporalId);
            AddOptional(fields, values, "archivo_temporal_id", job.ArchivoTemporalId);
            AddOptional(fields, values, "stored_gabinete", job.StoredGabinete);
            AddOptional(fields, values, "stored_id_documento", job.StoredIdDocumento);
            AddOptional(fields, values, "stored_alias", job.StoredAlias);
            AddOptional(fields, values, "input_file_hash", job.InputFileHash);
            AddOptional(fields, values, "input_file_size_bytes", job.InputFileSizeBytes);
            AddOptional(fields, values, "detected_mime_type", job.DetectedMimeType);
            AddOptional(fields, values, "processor_job_id", job.ProcessorJobId);
            AddOptional(fields, values, "requested_output_json", job.RequestedOutputJson);
            AddOptional(fields, values, "metadata_json", job.MetadataJson);
            AddOptional(fields, values, "created_by_usuario_id", job.CreatedByUsuarioId);

            var options = new QueryOptions
            {
                TableName = "ra_docproc_job",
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

        public async Task<DocumentProcessingJob?> GetJobAsync(long jobId, string defaultDbAlias)
        {
            ValidateAlias(defaultDbAlias);
            if (jobId <= 0)
            {
                return null;
            }

            var query = BuildJobQuery(defaultDbAlias);
            query.Filters["id"] = jobId;
            query.Limit = 1;

            var result = await _engine.GetAllAsync<DocumentProcessingJob>(query);
            if (!result.Success)
            {
                throw new StorageProcessingException(result.ErrorKind == DatabaseErrorKind.DuplicateKey
                    ? "STORAGE_PROCESSING_DUPLICATE" : "DOCPROC_JOB_QUERY_FAILED", result.Cause);
            }

            return result.Data.FirstOrDefault();
        }

        public async Task<DocumentProcessingJob?> GetJobByProcessorAsync(
            string processorType,
            long processorJobId,
            string defaultDbAlias)
        {
            ValidateAlias(defaultDbAlias);
            if (processorJobId <= 0 || string.IsNullOrWhiteSpace(processorType))
            {
                return null;
            }

            var query = BuildJobQuery(defaultDbAlias);
            query.Filters["processor_type"] = processorType.Trim();
            query.Filters["processor_job_id"] = processorJobId;
            query.Limit = 1;

            var result = await _engine.GetAllAsync<DocumentProcessingJob>(query);
            if (!result.Success)
            {
                throw new InvalidOperationException(result.ErrorMessage);
            }

            return result.Data.FirstOrDefault();
        }

        public async Task<bool> AttachProcessorAsync(
            long jobId,
            string processorType,
            long? processorJobId,
            string status,
            string defaultDbAlias,
            string usuario)
        {
            ValidateAlias(defaultDbAlias);
            var options = BuildJobUpdate(defaultDbAlias, jobId);
            options.CampoParameterRegla =
            [
                Field("processor_type"),
                Field("processor_job_id"),
                Field("status"),
                Field("started_at"),
                Field("updated_at")
            ];
            options.ReglasValidacionCampo = new Dictionary<string, object>
            {
                ["processor_type"] = processorType,
                ["processor_job_id"] = NullIfMissing(processorJobId),
                ["status"] = status,
                ["started_at"] = DateTime.UtcNow,
                ["updated_at"] = DateTime.UtcNow
            };

            return await ExecuteUpdateAsync(options, usuario);
        }

        public async Task<bool> CompleteJobAsync(DocumentProcessingJob job, string defaultDbAlias, string usuario)
        {
            ValidateAlias(defaultDbAlias);
            ArgumentNullException.ThrowIfNull(job);

            var options = BuildJobUpdate(defaultDbAlias, job.Id);
            options.CampoParameterRegla =
            [
                Field("status"),
                Field("processor_type"),
                Field("processor_job_id"),
                Field("error_code"),
                Field("error_message"),
                Field("finished_at"),
                Field("updated_at")
            ];
            options.ReglasValidacionCampo = new Dictionary<string, object>
            {
                ["status"] = job.Status,
                ["processor_type"] = job.ProcessorType,
                ["processor_job_id"] = NullIfMissing(job.ProcessorJobId),
                ["error_code"] = NullIfMissing(job.ErrorCode),
                ["error_message"] = NullIfMissing(Trim(job.ErrorMessage)),
                ["finished_at"] = job.FinishedAt ?? DateTime.UtcNow,
                ["updated_at"] = DateTime.UtcNow
            };

            return await ExecuteUpdateAsync(options, usuario);
        }

        public async Task<bool> FailJobAsync(
            long jobId,
            string status,
            string errorCode,
            string errorMessage,
            string defaultDbAlias,
            string usuario)
        {
            ValidateAlias(defaultDbAlias);
            var options = BuildJobUpdate(defaultDbAlias, jobId);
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
                ["status"] = status,
                ["error_code"] = errorCode,
                ["error_message"] = Trim(errorMessage) ?? "Fallo de procesamiento documental.",
                ["finished_at"] = DateTime.UtcNow,
                ["updated_at"] = DateTime.UtcNow
            };

            return await ExecuteUpdateAsync(options, usuario);
        }

        public async Task<long> CreateArtifactAsync(DocumentProcessingArtifact artifact, string defaultDbAlias, string usuario)
        {
            ValidateAlias(defaultDbAlias);
            ArgumentNullException.ThrowIfNull(artifact);

            var options = new QueryOptions
            {
                TableName = "ra_docproc_artifact",
                DefaultAlias = defaultDbAlias,
                CampoParameterRegla =
                [
                    Field("docproc_job_id"),
                    Field("processor_type"),
                    Field("processor_artifact_id"),
                    Field("artifact_type"),
                    Field("artifact_path"),
                    Field("artifact_hash"),
                    Field("size_bytes"),
                    Field("mime_type"),
                    Field("access_policy"),
                    Field("created_at")
                ],
                ReglasValidacionCampo = new Dictionary<string, object>
                {
                    ["docproc_job_id"] = artifact.DocprocJobId,
                    ["processor_type"] = artifact.ProcessorType,
                    ["processor_artifact_id"] = NullIfMissing(artifact.ProcessorArtifactId),
                    ["artifact_type"] = artifact.ArtifactType,
                    ["artifact_path"] = artifact.ArtifactPath,
                    ["artifact_hash"] = NullIfMissing(artifact.ArtifactHash),
                    ["size_bytes"] = NullIfMissing(artifact.SizeBytes),
                    ["mime_type"] = NullIfMissing(artifact.MimeType),
                    ["access_policy"] = string.IsNullOrWhiteSpace(artifact.AccessPolicy) ? "owner" : artifact.AccessPolicy,
                    ["created_at"] = artifact.CreatedAt == default ? DateTime.UtcNow : artifact.CreatedAt
                }
            };

            if (_connections is not null && artifact.ProcessorArtifactId.HasValue)
                return await CreateReferencedArtifactAsync(artifact, options, defaultDbAlias);

            var result = await _engine.InsertDynamicWithValidationAsync(options, usuario, returnKey: true, keyName: "id");
            if (!result.Success)
            {
                throw new InvalidOperationException(result.ErrorMessage);
            }

            return result.Data.FirstOrDefault();
        }

        private async Task<long> CreateReferencedArtifactAsync(DocumentProcessingArtifact artifact, QueryOptions options, string alias)
        {
            if (_engine is not IDapperCrudTransactionalEngine writes)
                throw new StorageProcessingException("DOCPROC_TRANSACTION_ENGINE_REQUIRED");
            if (!_connections!.GetAvailableAliases().Contains(alias, StringComparer.OrdinalIgnoreCase))
                throw new StorageProcessingException("DOCPROC_ALIAS_UNKNOWN");
            using var connection = await _connections.GetOpenConnectionAsync(alias);
            using var transaction = connection.BeginTransaction();
            var diagnostics = new DatabaseOperationDiagnostics();
            try {
                var parent = await _engine.GetAllBeginTransAsync<DocumentProcessingJob>(new QueryOptions {
                    TableName = "ra_docproc_job", DefaultAlias = alias, RawSelect = "id AS Id", Filters = new() { ["id"] = artifact.DocprocJobId }, Limit = 1
                }, connection, transaction, true);
                if (!parent.Success) throw new StorageProcessingException("DOCPROC_DATABASE_FAILED", parent.Cause);
                if (!parent.Data.Any()) throw new StorageProcessingException("DOCPROC_JOB_NOT_FOUND");
                var previous = await _engine.GetAllBeginTransAsync<DocumentProcessingArtifact>(new QueryOptions {
                    TableName = "ra_docproc_artifact", DefaultAlias = alias,
                    RawSelect = "id AS Id,artifact_type AS ArtifactType,artifact_path AS ArtifactPath,artifact_hash AS ArtifactHash",
                    Filters = new() { ["docproc_job_id"] = artifact.DocprocJobId, ["processor_type"] = artifact.ProcessorType, ["processor_artifact_id"] = artifact.ProcessorArtifactId!.Value }, Limit = 1
                }, connection, transaction, true);
                if (!previous.Success) throw new StorageProcessingException("DOCPROC_DATABASE_FAILED", previous.Cause);
                var existing = previous.Data.SingleOrDefault();
                long id;
                if (existing is not null) {
                    if (existing.ArtifactType != artifact.ArtifactType || existing.ArtifactPath != artifact.ArtifactPath || existing.ArtifactHash != artifact.ArtifactHash)
                        throw new StorageProcessingException("DOCPROC_ARTIFACT_IDENTITY_CONFLICT");
                    id = existing.Id;
                }
                else {
                    options.IdentityColumn = "id";
                    var inserted = await writes.InsertLongBeginTransV2Async(options, connection, transaction, CancellationToken.None);
                    if (!inserted.Success) throw new StorageProcessingException("DOCPROC_DATABASE_FAILED", inserted.Cause);
                    id = inserted.Data.Single();
                }
                diagnostics.AttemptCommit(); transaction.Commit(); diagnostics.ConfirmCommit();
                return id;
            }
            catch (Exception primary) {
                diagnostics.Capture("docproc.reflect-artifact", primary);
                try { transaction.Rollback(); } catch (Exception secondary) { diagnostics.CaptureSecondary("docproc.reflect-artifact.rollback", secondary); }
                throw new DatabaseOperationDiagnosticException(diagnostics);
            }
        }

        public async Task<IReadOnlyList<DocumentProcessingArtifact>> ListArtifactsAsync(long jobId, string defaultDbAlias)
        {
            ValidateAlias(defaultDbAlias);
            if (jobId <= 0)
            {
                return Array.Empty<DocumentProcessingArtifact>();
            }

            var query = new QueryOptions
            {
                TableName = "ra_docproc_artifact",
                DefaultAlias = defaultDbAlias,
                Columns =
                [
                    "id AS Id",
                    "docproc_job_id AS DocprocJobId",
                    "processor_type AS ProcessorType",
                    "processor_artifact_id AS ProcessorArtifactId",
                    "artifact_type AS ArtifactType",
                    "artifact_path AS ArtifactPath",
                    "artifact_hash AS ArtifactHash",
                    "size_bytes AS SizeBytes",
                    "mime_type AS MimeType",
                    "access_policy AS AccessPolicy",
                    "created_at AS CreatedAt"
                ],
                Filters = new Dictionary<string, object>
                {
                    ["docproc_job_id"] = jobId
                },
                OrderByFields =
                [
                    new OrderByField { Column = "created_at", Direction = "ASC" },
                    new OrderByField { Column = "id", Direction = "ASC" }
                ]
            };

            var result = await _engine.GetAllAsync<DocumentProcessingArtifact>(query);
            if (!result.Success)
            {
                throw new StorageProcessingException(result.ErrorKind == DatabaseErrorKind.DuplicateKey
                    ? "STORAGE_PROCESSING_DUPLICATE" : "DOCPROC_ARTIFACT_QUERY_FAILED", result.Cause);
            }

            return result.Data.ToList();
        }

        public async Task<long> CreateEventAsync(DocumentProcessingEvent documentEvent, string defaultDbAlias, string usuario)
        {
            ValidateAlias(defaultDbAlias);
            ArgumentNullException.ThrowIfNull(documentEvent);

            var options = new QueryOptions
            {
                TableName = "ra_docproc_event",
                DefaultAlias = defaultDbAlias,
                CampoParameterRegla =
                [
                    Field("docproc_job_id"),
                    Field("event_type"),
                    Field("event_status"),
                    Field("message"),
                    Field("error_code"),
                    Field("metadata_json"),
                    Field("created_at")
                ],
                ReglasValidacionCampo = new Dictionary<string, object>
                {
                    ["docproc_job_id"] = documentEvent.DocprocJobId,
                    ["event_type"] = documentEvent.EventType,
                    ["event_status"] = documentEvent.EventStatus,
                    ["message"] = NullIfMissing(Trim(documentEvent.Message)),
                    ["error_code"] = NullIfMissing(documentEvent.ErrorCode),
                    ["metadata_json"] = NullIfMissing(documentEvent.MetadataJson),
                    ["created_at"] = documentEvent.CreatedAt == default ? DateTime.UtcNow : documentEvent.CreatedAt
                }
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
                TableName = "ra_docproc_job",
                DefaultAlias = defaultDbAlias,
                Columns =
                [
                    "id AS Id",
                    "operation_id AS OperationId",
                    "source_type AS SourceType",
                    "ruta_temporal_id AS RutaTemporalId",
                    "archivo_temporal_id AS ArchivoTemporalId",
                    "stored_gabinete AS StoredGabinete",
                    "stored_id_documento AS StoredIdDocumento",
                    "stored_alias AS StoredAlias",
                    "stable_source_id AS StableSourceId",
                    "input_file_path AS InputFilePath",
                    "input_file_hash AS InputFileHash",
                    "input_file_size_bytes AS InputFileSizeBytes",
                    "file_extension AS FileExtension",
                    "detected_mime_type AS DetectedMimeType",
                    "processor_type AS ProcessorType",
                    "processor_job_id AS ProcessorJobId",
                    "status AS Status",
                    "priority AS Priority",
                    "requested_output_json AS RequestedOutputJson",
                    "metadata_json AS MetadataJson",
                    "error_code AS ErrorCode",
                    "error_message AS ErrorMessage",
                    "created_by_usuario_id AS CreatedByUsuarioId",
                    "started_at AS StartedAt",
                    "finished_at AS FinishedAt",
                    "created_at AS CreatedAt",
                    "updated_at AS UpdatedAt"
                ]
            };
        }

        private static QueryOptions BuildJobUpdate(string defaultDbAlias, long jobId)
        {
            if (jobId <= 0)
            {
                throw new ArgumentOutOfRangeException(nameof(jobId), "jobId debe ser mayor que cero.");
            }

            return new QueryOptions
            {
                TableName = "ra_docproc_job",
                DefaultAlias = defaultDbAlias,
                Filters = new Dictionary<string, object>
                {
                    ["id"] = jobId
                }
            };
        }

        private static void ValidateAlias(string defaultDbAlias)
        {
            if (string.IsNullOrWhiteSpace(defaultDbAlias))
            {
                throw new ArgumentException("DefaultDbAlias requerido", nameof(defaultDbAlias));
            }
        }

        private static void AddOptional(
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

        private static object NullIfMissing(object? value)
        {
            return value ?? null!;
        }

        private static string? Trim(string? value)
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
}
