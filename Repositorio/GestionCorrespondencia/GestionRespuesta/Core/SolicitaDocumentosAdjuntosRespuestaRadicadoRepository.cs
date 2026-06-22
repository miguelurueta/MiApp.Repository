using System.Diagnostics;
using MiApp.DTOs.DTOs.GestionCorrespondencia.GestionRespuesta.Core;
using MiApp.DTOs.DTOs.Errors;
using MiApp.DTOs.DTOs.Utilidades;
using MiApp.Repository.DataAccess;
using MiApp.Repository.Repositorio.DataAccess;
using Microsoft.Extensions.Logging;

namespace MiApp.Repository.Repositorio.GestionCorrespondencia.GestionRespuesta.Core
{
    public interface ISolicitaDocumentosAdjuntosRespuestaRadicadoRepository
    {
        Task<AppResponses<List<DocumentoAdjuntoRespuestaRadicadoDto>>> SolicitaDocumentosAdjuntosRespuestaRadicadoAsync(long idRespuestaRadicado, string defaultDbAlias);
    }

    public sealed class SolicitaDocumentosAdjuntosRespuestaRadicadoRepository : ISolicitaDocumentosAdjuntosRespuestaRadicadoRepository
    {
        private readonly IDapperCrudEngine _crudEngine;
        private readonly ILogger<SolicitaDocumentosAdjuntosRespuestaRadicadoRepository> _logger;

        public SolicitaDocumentosAdjuntosRespuestaRadicadoRepository(
            IDapperCrudEngine crudEngine,
            ILogger<SolicitaDocumentosAdjuntosRespuestaRadicadoRepository> logger)
        {
            _crudEngine = crudEngine;
            _logger = logger;
        }

        public async Task<AppResponses<List<DocumentoAdjuntoRespuestaRadicadoDto>>> SolicitaDocumentosAdjuntosRespuestaRadicadoAsync(long idRespuestaRadicado, string defaultDbAlias)
        {
            try
            {
                if (string.IsNullOrWhiteSpace(defaultDbAlias))
                {
                    return Validation("defaultDbAlias", "DefaultDbAlias requerido");
                }

                if (idRespuestaRadicado <= 0)
                {
                    return Validation("idRespuestaRadicado", "IdRespuestaRadicado requerido");
                }

                var sw = Stopwatch.StartNew();
                var query = _crudEngine.CreateQuery();
                query.DefaultAlias = defaultDbAlias.Trim();
                query.TableName = "ra_anexos_respuesta";
                query.RawSelect = @"
id_anexo_respuesta AS IdAnexoRespuesta,
ra_respuesta_radicado_ID_RESPUESTA_RADICADO AS IdRespuestaRadicado,
'' AS Radicado,
'' AS Asunto,
'AnexoRespuesta' AS TipoAdjunto,
id_imagen_gabinete AS IdImagen,
COALESCE(nombre_gabinete, '') AS Gabinete,
COALESCE(nombre_archivo, '') AS NombreArchivo";
                query.Filters = new Dictionary<string, object>
                {
                    { "ra_respuesta_radicado_ID_RESPUESTA_RADICADO", idRespuestaRadicado }
                };
                query.OrderByFields =
                [
                    new OrderByField { Column = "id_anexo_respuesta", Direction = "DESC" }
                ];

                var queryResult = await _crudEngine.GetAllAsync<DocumentoAdjuntoRespuestaRadicadoDto>(query);
                sw.Stop();

                if (!queryResult.Success)
                {
                    return new AppResponses<List<DocumentoAdjuntoRespuestaRadicadoDto>>
                    {
                        success = false,
                        message = string.IsNullOrWhiteSpace(queryResult.ErrorMessage) ? "Error en consulta de anexos respuesta" : queryResult.ErrorMessage,
                        data = [],
                        errors =
                        [
                            new AppError
                            {
                                Type = "Query",
                                Field = "ra_anexos_respuesta",
                                Message = queryResult.ErrorMessage
                            }
                        ]
                    };
                }

                var rows = queryResult.Data?.ToList() ?? [];

                _logger.LogInformation(
                    "SolicitaDocumentosAdjuntosRespuestaRadicado: idRespuestaRadicado={IdRespuestaRadicado} alias={Alias} rows={Rows} ms={Ms}",
                    idRespuestaRadicado,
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
                            Field = "idRespuestaRadicado",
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
