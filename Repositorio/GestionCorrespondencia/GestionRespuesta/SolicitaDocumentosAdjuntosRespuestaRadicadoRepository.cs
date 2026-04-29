using System.Diagnostics;
using Dapper;
using MiApp.DTOs.DTOs.GestionCorrespondencia.GestionRespuesta;
using MiApp.DTOs.DTOs.Errors;
using MiApp.DTOs.DTOs.Utilidades;
using MiApp.Repository.Repositorio.DataAccess;
using Microsoft.Extensions.Logging;

namespace MiApp.Repository.Repositorio.GestionCorrespondencia.GestionRespuesta
{
    public interface ISolicitaDocumentosAdjuntosRespuestaRadicadoRepository
    {
        Task<AppResponses<List<DocumentoAdjuntoRespuestaRadicadoDto>>> SolicitaDocumentosAdjuntosRespuestaRadicadoAsync(long idTareaWf, string defaultDbAlias);
    }

    public sealed class SolicitaDocumentosAdjuntosRespuestaRadicadoRepository : ISolicitaDocumentosAdjuntosRespuestaRadicadoRepository
    {
        private readonly IDbConnectionFactory _dbConnectionFactory;
        private readonly ILogger<SolicitaDocumentosAdjuntosRespuestaRadicadoRepository> _logger;

        public SolicitaDocumentosAdjuntosRespuestaRadicadoRepository(
            IDbConnectionFactory dbConnectionFactory,
            ILogger<SolicitaDocumentosAdjuntosRespuestaRadicadoRepository> logger)
        {
            _dbConnectionFactory = dbConnectionFactory;
            _logger = logger;
        }

        public async Task<AppResponses<List<DocumentoAdjuntoRespuestaRadicadoDto>>> SolicitaDocumentosAdjuntosRespuestaRadicadoAsync(long idTareaWf, string defaultDbAlias)
        {
            try
            {
                if (string.IsNullOrWhiteSpace(defaultDbAlias))
                {
                    return Validation("defaultDbAlias", "DefaultDbAlias requerido");
                }

                if (idTareaWf <= 0)
                {
                    return Validation("idTareaWf", "IdTareaWf requerido");
                }

                const string sql = @"
SELECT rr.ID_RESPUESTA_RADICADO AS IdRespuestaRadicado,
       COALESCE(rr.RADICADO, '') AS Radicado,
       COALESCE(rr.ASUNTO, '') AS Asunto,
       'DocumentoPrincipal' AS TipoAdjunto,
       rr.IdImagen AS IdImagen,
       COALESCE(rr.Gabinete, '') AS Gabinete
FROM ra_respuesta_radicado rr
WHERE rr.ID_TAREA_WF = @idTareaWf
  AND rr.IdImagen IS NOT NULL

UNION ALL

SELECT rr.ID_RESPUESTA_RADICADO AS IdRespuestaRadicado,
       COALESCE(rr.RADICADO, '') AS Radicado,
       COALESCE(rr.ASUNTO, '') AS Asunto,
       'DocumentoRespuesta' AS TipoAdjunto,
       rr.IdImagenRespuesta AS IdImagen,
       COALESCE(rr.GabineteRespuesta, '') AS Gabinete
FROM ra_respuesta_radicado rr
WHERE rr.ID_TAREA_WF = @idTareaWf
  AND rr.IdImagenRespuesta IS NOT NULL
ORDER BY IdRespuestaRadicado DESC";

                using var conn = await _dbConnectionFactory.GetOpenConnectionAsync(defaultDbAlias.Trim());
                var sw = Stopwatch.StartNew();
                var rows = (await conn.QueryAsync<DocumentoAdjuntoRespuestaRadicadoDto>(sql, new { idTareaWf })).AsList();
                sw.Stop();

                _logger.LogInformation(
                    "SolicitaDocumentosAdjuntosRespuestaRadicado: idTareaWf={IdTareaWf} alias={Alias} rows={Rows} ms={Ms}",
                    idTareaWf,
                    defaultDbAlias.Trim(),
                    rows.Count,
                    sw.ElapsedMilliseconds);

                return new AppResponses<List<DocumentoAdjuntoRespuestaRadicadoDto>>
                {
                    success = true,
                    message = rows.Count == 0 ? "Sin resultados" : "YES",
                    data = rows,
                    meta = new AppMeta { Status = rows.Count == 0 ? "empty" : "success" },
                    errors = []
                };
            }
            catch (Exception ex)
            {
                return new AppResponses<List<DocumentoAdjuntoRespuestaRadicadoDto>>
                {
                    success = false,
                    message = "Error al consultar documentos adjuntos de respuesta radicado",
                    data = [],
                    errors =
                    [
                        new AppError
                        {
                            Type = "Exception",
                            Field = "idTareaWf",
                            Message = ex.Message
                        }
                    ]
                };
            }
        }

        private static AppResponses<List<DocumentoAdjuntoRespuestaRadicadoDto>> Validation(string field, string message)
        {
            return new AppResponses<List<DocumentoAdjuntoRespuestaRadicadoDto>>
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
    }
}
