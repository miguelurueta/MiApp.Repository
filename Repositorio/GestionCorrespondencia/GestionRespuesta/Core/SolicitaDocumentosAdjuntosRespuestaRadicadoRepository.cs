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
        Task<AppResponses<DocumentoAdjuntoRespuestaRadicadoListDto>> SolicitaDocumentosAdjuntosRespuestaRadicadoAsync(
            long idRespuestaRadicado,
            string defaultDbAlias,
            DocumentoAdjuntoRespuestaRadicadoQueryDto query);
        Task<AppResponses<bool>> UsuarioTieneAccesoRespuestaRadicadoAsync(long idRespuestaRadicado, int usuarioId, string defaultDbAlias);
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
            var result = await SolicitaDocumentosAdjuntosRespuestaRadicadoAsync(
                idRespuestaRadicado,
                defaultDbAlias,
                new DocumentoAdjuntoRespuestaRadicadoQueryDto
                {
                    Page = 1,
                    PageSize = 100,
                    SortField = "idAnexoRespuesta",
                    SortDir = "DESC",
                    IncludeTotal = false
                });

            if (!result.success)
            {
                return new AppResponses<List<DocumentoAdjuntoRespuestaRadicadoDto>>
                {
                    success = false,
                    message = result.message,
                    data = [],
                    meta = result.meta,
                    errors = result.errors
                };
            }

            var rows = result.data.Items.Select(item => new DocumentoAdjuntoRespuestaRadicadoDto
            {
                IdAnexoRespuesta = Convert.ToInt32(item.IdAnexoRespuesta),
                IdRespuestaRadicado = Convert.ToInt32(item.IdRespuestaRadicado),
                Radicado = item.Radicado ?? string.Empty,
                Asunto = item.Asunto ?? string.Empty,
                TipoAdjunto = item.TipoAdjunto,
                IdImagen = item.IdImagen,
                Gabinete = item.Gabinete,
                NombreArchivo = item.NombreArchivo
            }).ToList();

            return new AppResponses<List<DocumentoAdjuntoRespuestaRadicadoDto>>
            {
                success = true,
                message = rows.Count == 0 ? "Sin resultados" : "YES",
                data = rows,
                meta = result.meta,
                errors = []
            };
        }

        public async Task<AppResponses<DocumentoAdjuntoRespuestaRadicadoListDto>> SolicitaDocumentosAdjuntosRespuestaRadicadoAsync(
            long idRespuestaRadicado,
            string defaultDbAlias,
            DocumentoAdjuntoRespuestaRadicadoQueryDto query)
        {
            try
            {
                if (string.IsNullOrWhiteSpace(defaultDbAlias))
                {
                    return ValidationList("defaultDbAlias", "DefaultDbAlias requerido", idRespuestaRadicado, query);
                }

                if (idRespuestaRadicado <= 0)
                {
                    return ValidationList("idRespuestaRadicado", "IdRespuestaRadicado requerido", idRespuestaRadicado, query);
                }

                var sw = Stopwatch.StartNew();
                var options = BuildListQuery(defaultDbAlias, idRespuestaRadicado, query);

                var queryResult = await _crudEngine.GetAllAsync<DocumentoAdjuntoRespuestaRadicadoItemDto>(options);
                var totalRecords = 0;
                if (query.IncludeTotal)
                {
                    var countQuery = _crudEngine.CreateQuery();
                    countQuery.DefaultAlias = defaultDbAlias.Trim();
                    countQuery.TableName = "ra_anexos_respuesta";
                    countQuery.RawSelect = "COUNT(1) AS TotalRecords";
                    countQuery.Filters = new Dictionary<string, object>
                    {
                        { "ra_respuesta_radicado_ID_RESPUESTA_RADICADO", idRespuestaRadicado }
                    };

                    var countResult = await _crudEngine.GetAllAsync<DocumentoAdjuntoRespuestaRadicadoCountRow>(countQuery);
                    if (!countResult.Success)
                    {
                        return QueryErrorList(countResult.ErrorMessage, idRespuestaRadicado, query);
                    }

                    totalRecords = countResult.Data?.FirstOrDefault()?.TotalRecords ?? 0;
                }
                sw.Stop();

                if (!queryResult.Success)
                {
                    return QueryErrorList(queryResult.ErrorMessage, idRespuestaRadicado, query);
                }

                var rows = queryResult.Data?.ToList() ?? [];
                if (!query.IncludeTotal)
                {
                    totalRecords = rows.Count;
                }

                _logger.LogInformation(
                    "SolicitaDocumentosAdjuntosRespuestaRadicado: idRespuestaRadicado={IdRespuestaRadicado} alias={Alias} rows={Rows} total={TotalRecords} page={Page} pageSize={PageSize} ms={Ms}",
                    idRespuestaRadicado,
                    defaultDbAlias.Trim(),
                    rows.Count,
                    totalRecords,
                    query.Page,
                    query.PageSize,
                    sw.ElapsedMilliseconds);

                return new AppResponses<DocumentoAdjuntoRespuestaRadicadoListDto>
                {
                    success = true,
                    message = rows.Count == 0 ? "Sin resultados" : "YES",
                    data = new DocumentoAdjuntoRespuestaRadicadoListDto
                    {
                        IdRespuestaRadicado = idRespuestaRadicado,
                        Page = query.Page,
                        PageSize = query.PageSize,
                        TotalRecords = totalRecords,
                        Items = rows
                    },
                    meta = new AppMeta
                    {
                        Status = rows.Count == 0 ? "empty" : "success",
                        Total = totalRecords,
                        Page = query.Page,
                        PageSize = query.PageSize
                    },
                    errors = []
                };
            }
            catch (Exception ex)
            {
                return new AppResponses<DocumentoAdjuntoRespuestaRadicadoListDto>
                {
                    success = false,
                    message = "Error al consultar documentos adjuntos de respuesta radicado",
                    data = EmptyList(idRespuestaRadicado, query),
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

        public async Task<AppResponses<bool>> UsuarioTieneAccesoRespuestaRadicadoAsync(long idRespuestaRadicado, int usuarioId, string defaultDbAlias)
        {
            try
            {
                if (string.IsNullOrWhiteSpace(defaultDbAlias))
                {
                    return ValidationBool("defaultDbAlias", "DefaultDbAlias requerido");
                }

                if (idRespuestaRadicado <= 0)
                {
                    return ValidationBool("idRespuestaRadicado", "IdRespuestaRadicado requerido");
                }

                if (usuarioId <= 0)
                {
                    return ValidationBool("usuarioid", "UsuarioId invalido");
                }

                var query = _crudEngine.CreateQuery();
                query.DefaultAlias = defaultDbAlias.Trim();
                query.TableName = "ra_respuesta_radicado";
                query.RawSelect = "ID_RESPUESTA_RADICADO AS IdRespuestaRadicado";
                query.Filters = new Dictionary<string, object>
                {
                    { "ID_RESPUESTA_RADICADO", idRespuestaRadicado }
                };
                query.Limit = 1;

                var result = await _crudEngine.GetAllAsync<DocumentoAdjuntoRespuestaRadicadoAccessRow>(query);
                if (!result.Success)
                {
                    return new AppResponses<bool>
                    {
                        success = false,
                        message = string.IsNullOrWhiteSpace(result.ErrorMessage) ? "Error validando acceso a respuesta radicada" : result.ErrorMessage,
                        data = false,
                        errors =
                        [
                            new AppError
                            {
                                Type = "Query",
                                Field = "ra_respuesta_radicado",
                                Message = result.ErrorMessage
                            }
                        ]
                    };
                }

                return new AppResponses<bool>
                {
                    success = true,
                    message = "YES",
                    data = result.Data?.Any() == true,
                    meta = new AppMeta { Status = result.Data?.Any() == true ? "success" : "forbidden" },
                    errors = []
                };
            }
            catch (Exception ex)
            {
                return new AppResponses<bool>
                {
                    success = false,
                    message = "Error validando acceso a respuesta radicada",
                    data = false,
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

        private static QueryOptions BuildListQuery(string defaultDbAlias, long idRespuestaRadicado, DocumentoAdjuntoRespuestaRadicadoQueryDto query)
        {
            var options = new QueryOptions
            {
                DefaultAlias = defaultDbAlias.Trim(),
                TableName = "ra_anexos_respuesta",
                RawSelect = @"
id_anexo_respuesta AS IdAnexoRespuesta,
ra_respuesta_radicado_ID_RESPUESTA_RADICADO AS IdRespuestaRadicado,
id_imagen_gabinete AS IdImagen,
COALESCE(nombre_gabinete, '') AS Gabinete,
COALESCE(nombre_archivo, '') AS NombreArchivo,
'AnexoRespuesta' AS TipoAdjunto,
NULL AS Radicado,
NULL AS Asunto,
1 AS PermiteVisualizar,
1 AS PermiteEliminar",
                Filters = new Dictionary<string, object>
                {
                    { "ra_respuesta_radicado_ID_RESPUESTA_RADICADO", idRespuestaRadicado }
                },
                Limit = query.PageSize,
                Offset = (query.Page - 1) * query.PageSize,
                OrderByFields =
                [
                    new OrderByField { Column = ResolveSortColumn(query.SortField), Direction = query.SortDir }
                ]
            };

            return options;
        }

        private static string ResolveSortColumn(string sortField)
        {
            return sortField switch
            {
                "idImagen" => "id_imagen_gabinete",
                "nombreArchivo" => "nombre_archivo",
                "gabinete" => "nombre_gabinete",
                _ => "id_anexo_respuesta"
            };
        }

        private static AppResponses<DocumentoAdjuntoRespuestaRadicadoListDto> ValidationList(
            string field,
            string message,
            long idRespuestaRadicado,
            DocumentoAdjuntoRespuestaRadicadoQueryDto query)
        {
            return new AppResponses<DocumentoAdjuntoRespuestaRadicadoListDto>
            {
                success = false,
                message = message,
                data = EmptyList(idRespuestaRadicado, query),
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

        private static AppResponses<bool> ValidationBool(string field, string message)
        {
            return new AppResponses<bool>
            {
                success = false,
                message = message,
                data = false,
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

        private static AppResponses<DocumentoAdjuntoRespuestaRadicadoListDto> QueryErrorList(
            string? errorMessage,
            long idRespuestaRadicado,
            DocumentoAdjuntoRespuestaRadicadoQueryDto query)
        {
            return new AppResponses<DocumentoAdjuntoRespuestaRadicadoListDto>
            {
                success = false,
                message = string.IsNullOrWhiteSpace(errorMessage) ? "Error en consulta de anexos respuesta" : errorMessage,
                data = EmptyList(idRespuestaRadicado, query),
                errors =
                [
                    new AppError
                    {
                        Type = "Query",
                        Field = "ra_anexos_respuesta",
                        Message = errorMessage
                    }
                ]
            };
        }

        private static DocumentoAdjuntoRespuestaRadicadoListDto EmptyList(long idRespuestaRadicado, DocumentoAdjuntoRespuestaRadicadoQueryDto query)
        {
            return new DocumentoAdjuntoRespuestaRadicadoListDto
            {
                IdRespuestaRadicado = idRespuestaRadicado,
                Page = query.Page,
                PageSize = query.PageSize,
                TotalRecords = 0,
                Items = []
            };
        }

        private sealed class DocumentoAdjuntoRespuestaRadicadoCountRow
        {
            public int TotalRecords { get; set; }
        }

        private sealed class DocumentoAdjuntoRespuestaRadicadoAccessRow
        {
            public long IdRespuestaRadicado { get; set; }
        }
    }
}
