using System.Diagnostics;
using MiApp.DTOs.DTOs.Errors;
using MiApp.DTOs.DTOs.Utilidades;
using MiApp.Models.Models.GestionCorrespondencia.AgentContext.ContextoHistorico;
using MiApp.Repository.DataAccess;
using MiApp.Repository.Repositorio.GestionCorrespondencia.GestionRespuesta.Core;
using MiApp.Repository.Repositorio.GestorDocumental.Documentos.ReemplazoPdf;
using Microsoft.Extensions.Logging;

namespace MiApp.Repository.Repositorio.GestionCorrespondencia.GestionRespuesta.AgentContext.ContextoHistorico
{
    public interface IRespuestaHistoricalBackfillSourceRepository
    {
        Task<AppResponses<List<RespuestaHistoricalBackfillSourceRow>>> GetEffectiveBatchAsync(
            RespuestaHistoricalBackfillOptions options);

        Task<AppResponses<List<RespuestaHistoricalBackfillDocumentCandidate>>> ResolveDocumentsAsync(
            RespuestaHistoricalBackfillSourceRow source,
            string defaultDbAlias,
            string requestId);
    }

    public sealed class RespuestaHistoricalBackfillSourceRepository : IRespuestaHistoricalBackfillSourceRepository
    {
        private const string SourceTableName = "ra_respuesta_radicado";
        private const string MainDocumentCabinet = "IMP03GESTIONTMP";
        private const string RelatedDocumentCabinet = "CORRESPO";

        private readonly IDapperCrudEngine _engine;
        private readonly IReemplazoPdfDocumentLocationRepository _locationRepository;
        private readonly ISolicitaDocumentosAdjuntosRespuestaRadicadoRepository _attachmentsRepository;
        private readonly ILogger<RespuestaHistoricalBackfillSourceRepository> _logger;

        public RespuestaHistoricalBackfillSourceRepository(
            IDapperCrudEngine engine,
            IReemplazoPdfDocumentLocationRepository locationRepository,
            ISolicitaDocumentosAdjuntosRespuestaRadicadoRepository attachmentsRepository,
            ILogger<RespuestaHistoricalBackfillSourceRepository> logger)
        {
            _engine = engine;
            _locationRepository = locationRepository;
            _attachmentsRepository = attachmentsRepository;
            _logger = logger;
        }

        public async Task<AppResponses<List<RespuestaHistoricalBackfillSourceRow>>> GetEffectiveBatchAsync(
            RespuestaHistoricalBackfillOptions options)
        {
            var validation = ValidateOptions(options);
            if (!validation.success)
            {
                return validation;
            }

            var sw = Stopwatch.StartNew();
            var filters = BuildFilters(options);
            var query = new QueryOptions
            {
                TableName = SourceTableName,
                DefaultAlias = options.DefaultDbAlias.Trim(),
                RawSelect = @"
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
COALESCE(UPDATED_AT, FECHA_RESPUETA) AS SourceUpdatedAt",
                Filters = filters,
                RawConditions = BuildRawConditions(options, filters.Count > 0),
                OrderByFields =
                [
                    new OrderByField { Column = "ID_RESPUESTA_RADICADO", Direction = "ASC" }
                ],
                Limit = Math.Clamp(options.BatchSize, 1, 1000)
            };

            var result = await _engine.GetAllAsync<RespuestaHistoricalBackfillSourceRow>(query);
            sw.Stop();

            if (!result.Success)
            {
                _logger.LogWarning(
                    "RespuestaHistoricalBackfillSource batch query failed requestId={RequestId} alias={Alias} durationMs={DurationMs} errorCode={ErrorCode}",
                    options.RequestId,
                    options.DefaultDbAlias.Trim(),
                    sw.ElapsedMilliseconds,
                    result.ErrorCode);

                return Failure<List<RespuestaHistoricalBackfillSourceRow>>("Repository", SourceTableName, result.ErrorMessage, options.RequestId);
            }

            var rows = result.Data?.ToList() ?? [];
            _logger.LogInformation(
                "RespuestaHistoricalBackfillSource batch query requestId={RequestId} operationId={OperationId} fromId={FromId} toId={ToId} rows={Rows} durationMs={DurationMs} metaStatus={MetaStatus}",
                options.RequestId,
                options.OperationId,
                options.DesdeIdRespuestaRadicado,
                options.HastaIdRespuestaRadicado,
                rows.Count,
                sw.ElapsedMilliseconds,
                rows.Count == 0 ? "empty" : "success");

            return Success(rows, rows.Count == 0 ? "Sin resultados" : "OK", options.RequestId);
        }

        public async Task<AppResponses<List<RespuestaHistoricalBackfillDocumentCandidate>>> ResolveDocumentsAsync(
            RespuestaHistoricalBackfillSourceRow source,
            string defaultDbAlias,
            string requestId)
        {
            if (source == null || source.IdRespuestaRadicado <= 0)
            {
                return Failure<List<RespuestaHistoricalBackfillDocumentCandidate>>("Validation", "source", "Respuesta fuente requerida", requestId);
            }

            if (string.IsNullOrWhiteSpace(defaultDbAlias))
            {
                return Failure<List<RespuestaHistoricalBackfillDocumentCandidate>>("Validation", "defaultDbAlias", "DefaultDbAlias requerido", requestId);
            }

            var candidates = new List<RespuestaHistoricalBackfillDocumentCandidate>();

            var mainDocuments = await ResolveMainDocumentsByRespuestaAsync(source, defaultDbAlias, requestId);
            if (mainDocuments.success)
            {
                candidates.AddRange(mainDocuments.data ?? []);
            }
            else
            {
                _logger.LogWarning(
                    "RespuestaHistoricalBackfillSource main document query failed requestId={RequestId} idRespuestaRadicado={IdRespuestaRadicado} errorCode={ErrorCode}",
                    requestId,
                    source.IdRespuestaRadicado,
                    "CTX_HIST_MAIN_DOCUMENT_QUERY_FAILED");
            }

            var attachments = await _attachmentsRepository.SolicitaDocumentosAdjuntosRespuestaRadicadoAsync(
                source.IdRespuestaRadicado,
                defaultDbAlias);

            if (attachments.success)
            {
                foreach (var attachment in attachments.data ?? [])
                {
                    if (attachment.IdImagen <= 0 || string.IsNullOrWhiteSpace(attachment.Gabinete))
                    {
                        continue;
                    }

                    candidates.Add(new RespuestaHistoricalBackfillDocumentCandidate
                    {
                        SourceType = "anexo",
                        IdRespuestaRadicado = source.IdRespuestaRadicado,
                        IdAnexoRespuesta = attachment.IdAnexoRespuesta,
                        IdDocumento = attachment.IdImagen,
                        Gabinete = attachment.Gabinete.Trim(),
                        StableSourceId = BuildAttachmentStableSourceId(source.IdRespuestaRadicado, attachment.IdAnexoRespuesta, attachment.Gabinete.Trim(), attachment.IdImagen),
                        NombreArchivo = attachment.NombreArchivo,
                        ContentHash = BuildSourceHash(source.IdRespuestaRadicado, attachment.IdImagen, source.SourceUpdatedAt)
                    });
                }
            }
            else
            {
                _logger.LogWarning(
                    "RespuestaHistoricalBackfillSource attachment resolution failed requestId={RequestId} idRespuestaRadicado={IdRespuestaRadicado} errorCode={ErrorCode}",
                    requestId,
                    source.IdRespuestaRadicado,
                    "CTX_HIST_ATTACHMENT_QUERY_FAILED");
            }

            return Success(candidates, candidates.Count == 0 ? "Sin documentos" : "OK", requestId);
        }

        private async Task<AppResponses<List<RespuestaHistoricalBackfillDocumentCandidate>>> ResolveMainDocumentsByRespuestaAsync(
            RespuestaHistoricalBackfillSourceRow source,
            string defaultDbAlias,
            string requestId)
        {
            try
            {
                var candidates = new List<RespuestaHistoricalBackfillDocumentCandidate>();

                var mainDocuments = await QueryCabinetDocumentsAsync(
                    MainDocumentCabinet,
                    "IDREGISTRORESP",
                    source.IdRespuestaRadicado,
                    source,
                    defaultDbAlias,
                    requestId);

                if (!mainDocuments.success)
                {
                    return mainDocuments;
                }

                candidates.AddRange(mainDocuments.data ?? []);

                if (!string.IsNullOrWhiteSpace(source.Radicado))
                {
                    var relatedDocuments = await QueryCabinetDocumentsAsync(
                        RelatedDocumentCabinet,
                        "ENLASE",
                        source.Radicado.Trim(),
                        source,
                        defaultDbAlias,
                        requestId);

                    if (!relatedDocuments.success)
                    {
                        return relatedDocuments;
                    }

                    candidates.AddRange(relatedDocuments.data ?? []);
                }

                return Success(candidates, candidates.Count == 0 ? "Sin documentos principales" : "OK", requestId);
            }
            catch (Exception ex)
            {
                return Failure<List<RespuestaHistoricalBackfillDocumentCandidate>>(
                    "Repository",
                    MainDocumentCabinet,
                    ex.Message,
                    requestId);
            }
        }

        private async Task<AppResponses<List<RespuestaHistoricalBackfillDocumentCandidate>>> QueryCabinetDocumentsAsync(
            string cabinet,
            string filterColumn,
            object filterValue,
            RespuestaHistoricalBackfillSourceRow source,
            string defaultDbAlias,
            string requestId)
        {
            var query = new QueryOptions
            {
                TableName = cabinet,
                DefaultAlias = defaultDbAlias.Trim(),
                RawSelect = "ID AS IdDocumento",
                Filters = new Dictionary<string, object>
                {
                    [filterColumn] = filterValue
                },
                OrderByFields =
                [
                    new OrderByField { Column = "ID", Direction = "ASC" }
                ]
            };

            var result = await _engine.GetAllAsync<RespuestaHistoricalMainDocumentRow>(query);
            if (!result.Success)
            {
                return Failure<List<RespuestaHistoricalBackfillDocumentCandidate>>(
                    "Repository",
                    cabinet,
                    result.ErrorMessage ?? $"No fue posible consultar documentos en {cabinet}",
                    requestId);
            }

            var candidates = (result.Data ?? [])
                .Where(row => row.IdDocumento > 0)
                .Select(row => new RespuestaHistoricalBackfillDocumentCandidate
                {
                    SourceType = "principal",
                    IdRespuestaRadicado = source.IdRespuestaRadicado,
                    IdDocumento = row.IdDocumento,
                    Gabinete = cabinet,
                    StableSourceId = BuildMainStableSourceId(source.IdRespuestaRadicado, cabinet, row.IdDocumento),
                    ContentHash = BuildSourceHash(source.IdRespuestaRadicado, row.IdDocumento, source.SourceUpdatedAt)
                })
                .ToList();

            return Success(candidates, candidates.Count == 0 ? "Sin documentos" : "OK", requestId);
        }

        public static string BuildMainStableSourceId(long idRespuestaRadicado, string gabinete, long idDocumento)
        {
            return $"historico:principal:{idRespuestaRadicado}:{gabinete}:{idDocumento}";
        }

        public static string BuildAttachmentStableSourceId(long idRespuestaRadicado, long idAnexoRespuesta, string gabinete, long idDocumento)
        {
            return $"historico:anexo:{idRespuestaRadicado}:{idAnexoRespuesta}:{gabinete}:{idDocumento}";
        }

        private static Dictionary<string, object> BuildFilters(RespuestaHistoricalBackfillOptions options)
        {
            var filters = new Dictionary<string, object>();
            if (!string.IsNullOrWhiteSpace(options.TramiteDocumento))
            {
                filters["TRAMITE_DOCUMENTO"] = options.TramiteDocumento.Trim();
            }

            return filters;
        }

        private static List<string> BuildRawConditions(RespuestaHistoricalBackfillOptions options, bool hasStructuredFilters)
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

        private static string BuildSourceHash(long idRespuestaRadicado, long idDocumento, DateTime? sourceUpdatedAt)
        {
            return $"{idRespuestaRadicado}:{idDocumento}:{sourceUpdatedAt:O}";
        }

        private static AppResponses<List<RespuestaHistoricalBackfillSourceRow>> ValidateOptions(RespuestaHistoricalBackfillOptions? options)
        {
            if (options == null)
            {
                return Failure<List<RespuestaHistoricalBackfillSourceRow>>("Validation", "options", "Opciones requeridas", string.Empty);
            }

            if (string.IsNullOrWhiteSpace(options.DefaultDbAlias))
            {
                return Failure<List<RespuestaHistoricalBackfillSourceRow>>("Validation", "defaultDbAlias", "DefaultDbAlias requerido", options.RequestId);
            }

            if (options.BatchSize <= 0 || options.BatchSize > 1000)
            {
                return Failure<List<RespuestaHistoricalBackfillSourceRow>>("Validation", "batchSize", "BatchSize debe estar entre 1 y 1000", options.RequestId);
            }

            return Success(new List<RespuestaHistoricalBackfillSourceRow>(), "OK", options.RequestId);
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
            var message = string.IsNullOrWhiteSpace(detail) ? "Error repositorio backfill contexto historico" : detail;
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

        private sealed class RespuestaHistoricalMainDocumentRow
        {
            public long IdDocumento { get; set; }
        }
    }
}
