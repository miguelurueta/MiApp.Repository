using MiApp.Repository.Repositorio.GestionCorrespondencia.GestionRespuesta.AgentContext.Comun;
using MiApp.DTOs.DTOs.Errors;
using MiApp.DTOs.DTOs.Utilidades;
using MiApp.Models.Models.GestionCorrespondencia.AgentContext.ContextoHistorico;
using MiApp.Repository.DataAccess;
using Microsoft.Extensions.Logging;

namespace MiApp.Repository.Repositorio.GestionCorrespondencia.GestionRespuesta.AgentContext.ContextoHistorico
{
    public interface IRespuestaHistoricalContextReadRepository
    {
        Task<AppResponses<List<RespuestaHistoricalContextReadModel>>> SearchContextAsync(
            RespuestaHistoricalContextQuery query,
            string defaultDbAlias,
            string requestId);

        Task<AppResponses<List<RespuestaHistoricalDocumentReadModel>>> SearchDocumentsAsync(
            IReadOnlyCollection<long> idRespuestaRadicado,
            RespuestaHistoricalContextQuery query,
            string defaultDbAlias,
            string requestId);
    }

    public sealed class RespuestaHistoricalContextReadRepository : IRespuestaHistoricalContextReadRepository
    {
        private readonly IDapperCrudEngine _dapperCrudEngine;
        private readonly ILogger<RespuestaHistoricalContextReadRepository> _logger;

        public RespuestaHistoricalContextReadRepository(
            IDapperCrudEngine dapperCrudEngine,
            ILogger<RespuestaHistoricalContextReadRepository> logger)
        {
            _dapperCrudEngine = dapperCrudEngine;
            _logger = logger;
        }

        public async Task<AppResponses<List<RespuestaHistoricalContextReadModel>>> SearchContextAsync(
            RespuestaHistoricalContextQuery query,
            string defaultDbAlias,
            string requestId)
        {
            try
            {
                if (query == null)
                {
                    return Validation<RespuestaHistoricalContextReadModel>("query", "Query requerido");
                }

                if (string.IsNullOrWhiteSpace(defaultDbAlias))
                {
                    return Validation<RespuestaHistoricalContextReadModel>("defaultDbAlias", "DefaultDbAlias requerido");
                }

                var options = BuildContextOptions(query, defaultDbAlias);
                var result = await _dapperCrudEngine.GetAllAsync<RespuestaHistoricalContextReadModel>(options);
                if (!result.Success)
                {
                    return Error<RespuestaHistoricalContextReadModel>(
                        "Error al consultar contexto historico",
                        string.Empty, result.Cause, "read-context", requestId);
                }

                var rows = result.Data?.ToList() ?? [];
                _logger.LogInformation(
                    "RespuestaHistoricalContextReadRepository.SearchContext requestId={RequestId} alias={Alias} rows={Rows}",
                    requestId,
                    defaultDbAlias.Trim(),
                    rows.Count);

                return new AppResponses<List<RespuestaHistoricalContextReadModel>>
                {
                    success = true,
                    message = rows.Count == 0 ? "Sin resultados" : "OK",
                    data = rows,
                    meta = new AppMeta { Status = rows.Count == 0 ? "empty" : "success", RequestId = requestId },
                    errors = []
                };
            }
            catch (Exception ex)
            {
                return Error<RespuestaHistoricalContextReadModel>("Error inesperado al consultar contexto historico", string.Empty, ex, "read-context", requestId);
            }
        }

        public async Task<AppResponses<List<RespuestaHistoricalDocumentReadModel>>> SearchDocumentsAsync(
            IReadOnlyCollection<long> idRespuestaRadicado,
            RespuestaHistoricalContextQuery query,
            string defaultDbAlias,
            string requestId)
        {
            try
            {
                if (idRespuestaRadicado == null || idRespuestaRadicado.Count == 0)
                {
                    return new AppResponses<List<RespuestaHistoricalDocumentReadModel>>
                    {
                        success = true,
                        message = "Sin resultados",
                        data = [],
                        meta = new AppMeta { Status = "empty", RequestId = requestId },
                        errors = []
                    };
                }

                if (query == null)
                {
                    return Validation<RespuestaHistoricalDocumentReadModel>("query", "Query requerido");
                }

                if (string.IsNullOrWhiteSpace(defaultDbAlias))
                {
                    return Validation<RespuestaHistoricalDocumentReadModel>("defaultDbAlias", "DefaultDbAlias requerido");
                }

                var options = BuildDocumentOptions(idRespuestaRadicado, query, defaultDbAlias);
                var result = await _dapperCrudEngine.GetAllAsync<RespuestaHistoricalDocumentReadModel>(options);
                if (!result.Success)
                {
                    return Error<RespuestaHistoricalDocumentReadModel>(
                        "Error al consultar documentos de contexto historico",
                        string.Empty, result.Cause, "read-documents", requestId);
                }

                var rows = result.Data?.ToList() ?? [];
                _logger.LogInformation(
                    "RespuestaHistoricalContextReadRepository.SearchDocuments requestId={RequestId} alias={Alias} rows={Rows}",
                    requestId,
                    defaultDbAlias.Trim(),
                    rows.Count);

                return new AppResponses<List<RespuestaHistoricalDocumentReadModel>>
                {
                    success = true,
                    message = rows.Count == 0 ? "Sin resultados" : "OK",
                    data = rows,
                    meta = new AppMeta { Status = rows.Count == 0 ? "empty" : "success", RequestId = requestId },
                    errors = []
                };
            }
            catch (Exception ex)
            {
                return Error<RespuestaHistoricalDocumentReadModel>("Error inesperado al consultar documentos de contexto historico", string.Empty, ex, "read-documents", requestId);
            }
        }

        private static QueryOptions BuildContextOptions(RespuestaHistoricalContextQuery query, string defaultDbAlias)
        {
            var filters = new Dictionary<string, object>();
            if (query.IdRespuestaRadicado.GetValueOrDefault() > 0)
            {
                filters["id_respuesta_radicado"] = query.IdRespuestaRadicado!.Value;
            }

            if (query.IdTareaWf.GetValueOrDefault() > 0)
            {
                filters["id_tarea_wf"] = query.IdTareaWf!.Value;
            }

            if (!string.IsNullOrWhiteSpace(query.Radicado))
            {
                filters["radicado"] = query.Radicado.Trim();
            }

            if (!string.IsNullOrWhiteSpace(query.TramiteDocumento))
            {
                filters["tramite_documento"] = query.TramiteDocumento.Trim();
            }

            return new QueryOptions
            {
                EnableAudit = false,
                TableName = "ra_context_history_context_index",
                DefaultAlias = defaultDbAlias.Trim(),
                Limit = Math.Max(1, query.MaxRespuestas),
                Filters = filters,
                Columns =
                [
                    "id AS Id",
                    "id_respuesta_radicado AS IdRespuestaRadicado",
                    "tramite_documento AS TramiteDocumento",
                    "radicado AS Radicado",
                    "id_tarea_wf AS IdTareaWf",
                    "fecha_respuesta AS FechaRespuesta",
                    "destinatario AS Destinatario",
                    "area_responsable AS AreaResponsable",
                    "usuario_responsable AS UsuarioResponsable",
                    "context_status AS ContextStatus",
                    "quality_score AS QualityScore",
                    "completeness_score AS CompletenessScore",
                    "freshness_score AS FreshnessScore",
                    "classification_confidence AS ClassificationConfidence",
                    "possible_misclassification AS PossibleMisclassification",
                    "candidate_tramites_json AS CandidateTramitesJson",
                    "summary_text AS SummaryText",
                    "indexed_at AS IndexedAt",
                    "source_updated_at AS SourceUpdatedAt"
                ],
                OrderByFields =
                [
                    new OrderByField { Column = "fecha_respuesta", Direction = "DESC" },
                    new OrderByField { Column = "id_respuesta_radicado", Direction = "DESC" }
                ]
            };
        }

        private static QueryOptions BuildDocumentOptions(
            IReadOnlyCollection<long> idRespuestaRadicado,
            RespuestaHistoricalContextQuery query,
            string defaultDbAlias)
        {
            var ids = idRespuestaRadicado.Where(x => x > 0).Distinct().ToArray();
            var rawConditions = new List<string>();

            if (!query.IncludeFailedDocuments)
            {
                rawConditions.Add("AND extraction_status <> 'failed'");
            }

            return new QueryOptions
            {
                EnableAudit = false,
                TableName = "ra_context_history_document_index",
                DefaultAlias = defaultDbAlias.Trim(),
                Limit = Math.Max(1, query.MaxDocumentos),
                RawConditions = rawConditions,
                MultiValueFilters = new Dictionary<string, List<object>>
                {
                    ["id_respuesta_radicado"] = ids.Cast<object>().ToList()
                },
                Columns =
                [
                    "id AS Id",
                    "id_respuesta_radicado AS IdRespuestaRadicado",
                    "stable_source_id AS StableSourceId",
                    "source_type AS SourceType",
                    "id_anexo_respuesta AS IdAnexoRespuesta",
                    "id_documento AS IdDocumento",
                    "gabinete AS Gabinete",
                    "extraction_status AS ExtractionStatus",
                    "summary_text AS SummaryText",
                    "fragments_json AS FragmentsJson",
                    "page_count AS PageCount",
                    "fragment_count AS FragmentCount",
                    "indexed_at AS IndexedAt",
                    "content_hash AS ContentHash",
                    "metadata_json AS MetadataJson"
                ],
                OrderByFields =
                [
                    new OrderByField { Column = "source_type", Direction = "ASC" },
                    new OrderByField { Column = "id", Direction = "ASC" }
                ]
            };
        }

        private static AppResponses<List<T>> Validation<T>(string field, string message)
        {
            return new AppResponses<List<T>>
            {
                success = false,
                message = message,
                data = [],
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

        private static AppResponses<List<T>> Error<T>(string message, string detail, Exception? cause = null, string operation = "read-context", string? requestId = null)
        {
            return new AppResponses<List<T>> {
                success = false, message = message, data = [],
                meta = new AppMeta { RequestId = requestId, Status = "error" },
                errors = [new AgentContextReadDiagnostic { Type = "Repository", Field = "contextoHistorico",
                    Message = "La lectura del contexto no pudo completarse.", Cause = cause, Operation = operation }]
            };
        }
    }
}
