using System.Text.RegularExpressions;
using MiApp.DTOs.DTOs.Errors;
using MiApp.DTOs.DTOs.GestorDocumental.Documentos.ListaDocumentosRadicados;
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

        private static readonly HashSet<string> CampoRadicadoWhitelist = new(StringComparer.OrdinalIgnoreCase)
        {
            "RADICADO", "ENLASE"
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

        public async Task<AppResponses<ListaDocumentosRadicadosQueryResultDto>> SolicitaDocumentosRelacionadosAsync(
            ListaDocumentosRadicadosTreeQueryRequestDto request,
            string defaultDbAlias)
        {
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

                if (string.IsNullOrWhiteSpace(request.CampoRadicado))
                {
                    return Validation("CampoRadicado", "CampoRadicado requerido");
                }

                var campoRadicado = request.CampoRadicado.Trim().ToUpperInvariant();
                if (!CampoRadicadoWhitelist.Contains(campoRadicado))
                {
                    return Validation("CampoRadicado", "CampoRadicado invalido");
                }

                if (string.IsNullOrWhiteSpace(request.Radicado))
                {
                    return Validation("Radicado", "Radicado requerido");
                }

                var radicado = request.Radicado.Trim();
                if (string.IsNullOrWhiteSpace(radicado))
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

                var filters = new Dictionary<string, object>();
                filters[campoRadicado] = radicado;

                if (request.StructuredFilters != null)
                {
                    foreach (var filter in request.StructuredFilters)
                    {
                        if (filter == null || string.IsNullOrWhiteSpace(filter.Field) || filter.Value == null)
                        {
                            continue;
                        }

                        var field = filter.Field.Trim();
                        if (!FilterWhitelist.Contains(field))
                        {
                            continue;
                        }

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

                var queryOptions = BuildQueryOptions(
                    gabinete,
                    defaultDbAlias.Trim(),
                    filters,
                    sortField,
                    sortDir,
                    page,
                    pageSize,
                    enablePagination,
                    documentRelationScope);

                var result = await _dapperCrudEngine.GetAllAsync<ListaDocumentosRadicadosLegacyRowDto>(queryOptions);
                if (result == null || !result.Success)
                {
                    return DataAccessError(result?.Message ?? "Sin respuesta del motor de datos");
                }

                var rows = result.Data?.ToList() ?? [];
                var totalRecords = rows.Count;
                if (enablePagination)
                {
                    var countOptions = BuildQueryOptions(
                        gabinete,
                        defaultDbAlias.Trim(),
                        filters,
                        sortField,
                        sortDir,
                        page,
                        pageSize,
                        enablePagination: false,
                        documentRelationScope);
                    countOptions.Columns = ["ID"];
                    countOptions.OrderByFields = [];

                    var countResult = await _dapperCrudEngine.GetAllAsync<ListaDocumentosRadicadosLegacyRowDto>(countOptions);
                    if (countResult == null || !countResult.Success)
                    {
                        return DataAccessError(countResult?.Message ?? "Sin respuesta del motor de datos");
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
            catch (Exception ex)
            {
                return new AppResponses<ListaDocumentosRadicadosQueryResultDto>
                {
                    success = false,
                    message = "Error al consultar documentos relacionados",
                    data = new ListaDocumentosRadicadosQueryResultDto(),
                    meta = new AppMeta { Status = "error" },
                    errors =
                    [
                        new AppError
                        {
                            Type = "Exception",
                            Field = "SolicitaDocumentosRelacionadosAsync",
                            Message = ex.Message
                        }
                    ]
                };
            }
        }

        private static QueryOptions BuildQueryOptions(
            string gabinete,
            string defaultDbAlias,
            Dictionary<string, object> filters,
            string sortField,
            string sortDir,
            int page,
            int pageSize,
            bool enablePagination,
            string documentRelationScope)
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

            ApplyDocumentRelationScope(queryOptions, documentRelationScope);

            if (enablePagination)
            {
                queryOptions.Limit = pageSize;
                queryOptions.Offset = (page - 1) * pageSize;
            }

            return queryOptions;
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

        private static AppResponses<ListaDocumentosRadicadosQueryResultDto> DataAccessError(string message)
        {
            return new AppResponses<ListaDocumentosRadicadosQueryResultDto>
            {
                success = false,
                message = "Error al consultar documentos relacionados",
                data = new ListaDocumentosRadicadosQueryResultDto(),
                meta = new AppMeta { Status = "error" },
                errors =
                [
                    new AppError
                    {
                        Type = "Repository",
                        Field = "SolicitaDocumentosRelacionadosAsync",
                        Message = message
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
