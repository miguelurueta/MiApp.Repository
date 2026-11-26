using System.Text.RegularExpressions;
using MiApp.Repository.Repositorio.DataAccess;
using MiApp.DTOs.DTOs.Errors;
using MiApp.DTOs.DTOs.GestorDocumental.Documentos.ListaDocumentosRadicados;
using MiApp.Models.Models.GestorDocumental.ContextoDocumental;
using MiApp.DTOs.DTOs.Utilidades;
using MiApp.Repository.DataAccess;

namespace MiApp.Repository.Repositorio.GestorDocumental.Documentos.ListaDocumentosRadicados
{
    public interface IListaDocumentosRadicadosRepository
    {
        Task<AppResponses<ListaDocumentosRadicadosQueryResultDto>> SolicitaDocumentosRelacionadosAsync(
            ListaDocumentosRadicadosTreeQueryRequestDto request,
            string defaultDbAlias);
    }

    public sealed class ListaDocumentosRadicadosRepository : IListaDocumentosRadicadosRepository
    {
        private static readonly Regex SqlIdentifierRegex = new("^[a-zA-Z0-9_]+$", RegexOptions.Compiled);
        private static readonly HashSet<string> SortWhitelist = new(StringComparer.OrdinalIgnoreCase)
        {
            "ID", "DBT", "PAG", "TIPODOCUMENTO", "ESTADO_FIRMA_DIGITAL", "ENLASE"
        };

        private static readonly HashSet<string> FilterWhitelist = new(StringComparer.OrdinalIgnoreCase)
        {
            "ID", "DBT", "PAG", "TIPODOCUMENTO", "ESTADO_FIRMA_DIGITAL", "ENLASE", "RADICADO"
        };

        private static readonly HashSet<string> DocumentRelationScopeWhitelist = new(StringComparer.OrdinalIgnoreCase)
        {
            "documentsOnly",
            "includeResponseAttachments",
            "responseAttachmentsOnly"
        };

        private readonly IDapperCrudEngine _dapperCrudEngine;

        public ListaDocumentosRadicadosRepository(IDapperCrudEngine dapperCrudEngine)
        {
            _dapperCrudEngine = dapperCrudEngine;
        }

        /// <summary>Consulta filas y total con relación documental confiable que los filtros del cliente no pueden sustituir.</summary>
        /// <param name="request">Contexto ya resuelto por servidor y filtros admitidos de presentación.</param>
        /// <param name="defaultDbAlias">Alias documental acreditado para la lectura parametrizada.</param>
        /// <returns>Documentos del contexto autorizado y total coherente, o error compatible de validación/datos.</returns>
        public async Task<AppResponses<ListaDocumentosRadicadosQueryResultDto>> SolicitaDocumentosRelacionadosAsync(
            ListaDocumentosRadicadosTreeQueryRequestDto request,
            string defaultDbAlias)
        {
            var etapaLectura = "validate";
            try
            {
                if (request == null)
                {
                    return Validation("request", "Request requerido");
                }

                if (string.IsNullOrWhiteSpace(defaultDbAlias))
                {
                    return Validation("defaultDbAlias", "DefaultDbAlias requerido");
                }

                if (string.IsNullOrWhiteSpace(request.NombreGabinete))
                {
                    return Validation("NombreGabinete", "NombreGabinete requerido");
                }

                var gabinete = request.NombreGabinete.Trim();
                if (!SqlIdentifierRegex.IsMatch(gabinete))
                {
                    return Validation("NombreGabinete", "NombreGabinete invalido");
                }

                var porDocumento = request.IdDocumentoResuelto is > 0;
                if (!porDocumento && string.IsNullOrWhiteSpace(request.CampoRadicado))
                {
                    return Validation("CampoRadicado", "CampoRadicado requerido");
                }

                var campoRadicado = request.CampoRadicado?.Trim().ToUpperInvariant() ?? string.Empty;
                if (!porDocumento && !ContextoDocumentalPolicyCatalog.IsDocumentRelationField(campoRadicado))
                {
                    return Validation("CampoRadicado", "CampoRadicado invalido");
                }

                if (!porDocumento && string.IsNullOrWhiteSpace(request.Radicado))
                {
                    return Validation("Radicado", "Radicado requerido");
                }

                var radicado = request.Radicado?.Trim() ?? string.Empty;
                if (!porDocumento && string.IsNullOrWhiteSpace(radicado))
                {
                    return Validation("Radicado", "Radicado requerido");
                }

                if (request.Page <= 0)
                {
                    return Validation("Page", "Page invalido");
                }

                if (request.PageSize <= 0)
                {
                    return Validation("PageSize", "PageSize invalido");
                }

                if (request.StructuredFilters == null)
                {
                    return Validation("StructuredFilters", "StructuredFilters requerido");
                }

                var documentRelationScope = string.IsNullOrWhiteSpace(request.DocumentRelationScope)
                    ? "documentsOnly"
                    : request.DocumentRelationScope.Trim();
                if (!DocumentRelationScopeWhitelist.Contains(documentRelationScope))
                {
                    return Validation("DocumentRelationScope", "DocumentRelationScope invalido");
                }

                var filters = new Dictionary<string, object>(StringComparer.OrdinalIgnoreCase);

                if (request.StructuredFilters != null)
                {
                    foreach (var filter in request.StructuredFilters)
                    {
                        if (filter == null || string.IsNullOrWhiteSpace(filter.Field) || filter.Value == null)
                        {
                            continue;
                        }

                        var field = filter.Field.Trim();
                        if (!FilterWhitelist.Contains(field) ||
                            ContextoDocumentalPolicyCatalog.IsAllowedRadicadoField(field) ||
                            (porDocumento && string.Equals(field, "ID", StringComparison.OrdinalIgnoreCase)))
                        {
                            continue;
                        }

                        if (porDocumento && !(request.CamposGabineteResueltos ?? []).Contains(field, StringComparer.OrdinalIgnoreCase))
                            continue;
                        var op = filter.Operator?.Trim();
                        if (!string.Equals(op, "=", StringComparison.OrdinalIgnoreCase) &&
                            !string.Equals(op, "eq", StringComparison.OrdinalIgnoreCase) &&
                            !string.Equals(op, "equals", StringComparison.OrdinalIgnoreCase))
                        {
                            continue;
                        }

                        filters[field] = filter.Value;
                    }
                }

                // La relación autorizada se impone fuera del recorrido de filtros del cliente.
                // Filas y total reciben la misma copia; ningún casing o alias puede sustituirla.
                filters[porDocumento ? "ID" : campoRadicado] = porDocumento ? request.IdDocumentoResuelto!.Value : radicado;

                var sortField = string.IsNullOrWhiteSpace(request.SortField) ? "ID" : request.SortField.Trim();
                if (!SortWhitelist.Contains(sortField))
                {
                    sortField = "ID";
                }

                var sortDir = string.Equals(request.SortDir, "DESC", StringComparison.OrdinalIgnoreCase)
                    ? "DESC"
                    : "ASC";

                var page = request.Page;
                var pageSize = Math.Min(request.PageSize, 5000);
                var enablePagination = request.EnablePagination ?? true;

                var queryOptions = ConstruirConsultaListadoParametrizada(
                    gabinete,
                    defaultDbAlias.Trim(),
                    filters,
                    sortField,
                    sortDir,
                    page,
                    pageSize,
                    enablePagination,
                    documentRelationScope, porDocumento);

                if (porDocumento) ConfigurarProyeccionDocumentoResuelto(queryOptions, request);

                etapaLectura = "read-rows";
                var result = await _dapperCrudEngine.GetAllAsync<ListaDocumentosRadicadosLegacyRowDto>(queryOptions);
                if (result == null || !result.Success)
                {
                    return CrearFalloLectura(result?.Cause, result?.ErrorCode ?? 0,
                        string.IsNullOrEmpty(result?.ErrorMessage) ? result?.Message : result.ErrorMessage, etapaLectura, "Repository");
                }

                var rows = result.Data?.ToList() ?? [];
                var totalRecords = rows.Count;
                if (enablePagination)
                {
                    var countOptions = ConstruirConsultaListadoParametrizada(
                        gabinete,
                        defaultDbAlias.Trim(),
                        filters,
                        sortField,
                        sortDir,
                        page,
                        pageSize,
                        enablePagination: false,
                        documentRelationScope, porDocumento);
                    if (porDocumento) ConfigurarProyeccionDocumentoResuelto(countOptions, request);
                    countOptions.Columns = ["ID"];
                    countOptions.RawSelect = string.Empty;
                    countOptions.OrderByFields = [];

                    etapaLectura = "read-total";
                    var countResult = await _dapperCrudEngine.GetAllAsync<ListaDocumentosRadicadosLegacyRowDto>(countOptions);
                    if (countResult == null || !countResult.Success)
                    {
                        return CrearFalloLectura(countResult?.Cause, countResult?.ErrorCode ?? 0,
                            string.IsNullOrEmpty(countResult?.ErrorMessage) ? countResult?.Message : countResult.ErrorMessage, etapaLectura, "Repository");
                    }

                    totalRecords = countResult.Data?.Count() ?? 0;
                }

                return new AppResponses<ListaDocumentosRadicadosQueryResultDto>
                {
                    success = true,
                    message = rows.Count == 0 ? "Sin resultados" : "OK",
                    data = new ListaDocumentosRadicadosQueryResultDto
                    {
                        Rows = rows,
                        TotalRecords = totalRecords
                    },
                    meta = new AppMeta
                    {
                        Status = "success",
                        Total = totalRecords,
                        Page = page,
                        PageSize = pageSize
                    },
                    errors = []
                };
            }
            catch (OperationCanceledException) { throw; }
            catch (Exception ex)
            {
                return CrearFalloLectura(ex, 0, null, etapaLectura, "Exception");
            }
        }

        /// <summary>Construye la misma selección parametrizada para filas y total, con ámbito técnico ya acreditado.</summary>
        /// <param name="gabinete">Nombre registrado y validado como identificador SQL.</param>
        /// <param name="defaultDbAlias">Alias documental autenticado.</param>
        /// <param name="filters">Filtros de presentación y predicado confiable impuesto por servidor.</param>
        /// <param name="sortField">Columna admitida para orden.</param>
        /// <param name="sortDir">Dirección ASC o DESC validada.</param>
        /// <param name="page">Página positiva solicitada.</param>
        /// <param name="pageSize">Tamaño acotado de página.</param>
        /// <param name="enablePagination">Indica si se aplica límite/desplazamiento.</param>
        /// <param name="documentRelationScope">Alcance de anexos del recorrido por radicado.</param>
        /// <param name="porDocumento">Indica selección por documento resuelto, sin dependencia de anexos RA.</param>
        /// <returns>Opciones de lectura sin escrituras ni evaluación de permisos de acciones.</returns>
        private static QueryOptions ConstruirConsultaListadoParametrizada(
            string gabinete,
            string defaultDbAlias,
            Dictionary<string, object> filters,
            string sortField,
            string sortDir,
            int page,
            int pageSize,
            bool enablePagination,
            string documentRelationScope, bool porDocumento = false)
        {
            var queryOptions = new QueryOptions
            {
                TableName = gabinete,
                DefaultAlias = defaultDbAlias,
                Columns =
                [
                    "ID",
                    "DBT",
                    "PAG",
                    "TIPODOCUMENTO",
                    "ESTADO_FIRMA_DIGITAL",
                    "ENLASE"
                ],
                Filters = new Dictionary<string, object>(filters, StringComparer.OrdinalIgnoreCase),
                OrderByFields =
                [
                    new OrderByField
                    {
                        Column = sortField,
                        Direction = sortDir
                    }
                ]
            };

            if (!porDocumento) ApplyDocumentRelationScope(queryOptions, documentRelationScope);

            if (enablePagination)
            {
                queryOptions.Limit = pageSize;
                queryOptions.Offset = (page - 1) * pageSize;
            }

            return queryOptions;
        }

        /// <summary>Proyecta solo columnas verificadas del gabinete y valores neutros compatibles para las ausentes.</summary>
        /// <param name="consulta">Consulta de filas o total ya limitada al documento resuelto.</param>
        /// <param name="solicitud">Ámbito y columnas fijados por servidor, excluidos de JSON.</param>
        private static void ConfigurarProyeccionDocumentoResuelto(QueryOptions consulta, ListaDocumentosRadicadosTreeQueryRequestDto solicitud)
        {
            var campos = new HashSet<string>(solicitud.CamposGabineteResueltos ?? [], StringComparer.OrdinalIgnoreCase);
            if (!campos.Contains("ID")) throw new InvalidOperationException("Resolved cabinet identity is unavailable.");
            consulta.RawSelect = string.Join(", ", new[] { "ID", "DBT", "PAG", "TIPODOCUMENTO", "ESTADO_FIRMA_DIGITAL", "ENLASE" }
                .Select(campo => campos.Contains(campo) ? campo : campo switch
                {
                    "DBT" or "PAG" => $"0 AS {campo}",
                    "ENLASE" => "NULL AS ENLASE",
                    _ => $"'' AS {campo}"
                }));
            consulta.OrderByFields = consulta.OrderByFields.Where(orden => campos.Contains(orden.Column)).ToList();
            if (consulta.OrderByFields.Count == 0) consulta.OrderByFields = [new OrderByField { Column = "ID", Direction = "ASC" }];
        }

        private static void ApplyDocumentRelationScope(QueryOptions queryOptions, string documentRelationScope)
        {
            if (string.Equals(documentRelationScope, "includeResponseAttachments", StringComparison.OrdinalIgnoreCase))
            {
                return;
            }

            queryOptions.RawParameters["NombreGabineteAnexo"] = queryOptions.TableName;
            var existsCondition =
                "EXISTS (SELECT 1 FROM ra_anexos_respuesta ar WHERE ar.nombre_gabinete = @NombreGabineteAnexo AND ar.id_imagen_gabinete = ID)";

            queryOptions.RawConditions.Add(
                string.Equals(documentRelationScope, "responseAttachmentsOnly", StringComparison.OrdinalIgnoreCase)
                    ? $"AND {existsCondition}"
                    : $"AND NOT {existsCondition}");
        }

        /// <summary>Conserva la causa interna y devuelve solo mensajes controlados del fallo de lectura.</summary>
        /// <param name="causa">Excepción original opcional; su cadena no se serializa ni registra.</param>
        /// <param name="codigoResultado">Código numérico observado en el resultado del motor.</param>
        /// <param name="mensajeOrigen">Detalle disponible solo en memoria para diagnóstico interno.</param>
        /// <param name="etapa">Etapa de lectura impuesta por el repositorio.</param>
        /// <param name="tipo">Tipo compatible Repository o Exception del error público.</param>
        /// <returns>Resultado fallido compatible con diagnóstico interno excluido de JSON.</returns>
        private static AppResponses<ListaDocumentosRadicadosQueryResultDto> CrearFalloLectura(
            Exception? causa, int codigoResultado, string? mensajeOrigen, string etapa, string tipo)
        {
            var diagnostico = new DatabaseOperationDiagnostics();
            diagnostico.Capture(etapa, causa);
            return new ResultadoLecturaListadoDocumental
            {
                DiagnosticoInterno = diagnostico, CodigoResultado = codigoResultado, MensajeOrigen = mensajeOrigen,
                success = false,
                message = "Error al consultar documentos relacionados",
                data = new ListaDocumentosRadicadosQueryResultDto(),
                meta = new AppMeta { Status = "error" },
                errors =
                [
                    new AppError
                    {
                        Type = tipo, Code = "GD_LISTA_DOCUMENTOS_QUERY_ERROR",
                        Field = "SolicitaDocumentosRelacionadosAsync",
                        Message = "Error al consultar documentos relacionados",
                        UserMessage = "No fue posible consultar la lista de documentos"
                    }
                ]
            };
        }

        private static AppResponses<ListaDocumentosRadicadosQueryResultDto> Validation(string field, string message)
        {
            return new AppResponses<ListaDocumentosRadicadosQueryResultDto>
            {
                success = false,
                message = message,
                data = new ListaDocumentosRadicadosQueryResultDto(),
                meta = new AppMeta { Status = "validation" },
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
