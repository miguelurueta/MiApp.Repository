using MiApp.DTOs.DTOs.Errors;
using MiApp.DTOs.DTOs.GestorDocumental.Editor;
using MiApp.DTOs.DTOs.Utilidades;
using MiApp.Models.Models.GestorDocumental.Editor;
using MiApp.Repository.DataAccess;

namespace MiApp.Repository.Repositorio.GestorDocumental.Editor
{
    public interface IGuardaEditorDocumentRepository
    {
        Task<AppResponses<RaEditorDocument?>> GuardaEditorDocumentAsync(GuardaEditorDocumentRequestDto request, string defaultDbAlias);
    }

    public sealed class GuardaEditorDocumentRepository : IGuardaEditorDocumentRepository
    {
        private readonly IDapperCrudEngine _dapperCrudEngine;

        public GuardaEditorDocumentRepository(IDapperCrudEngine dapperCrudEngine)
        {
            _dapperCrudEngine = dapperCrudEngine;
        }

        public async Task<AppResponses<RaEditorDocument?>> GuardaEditorDocumentAsync(GuardaEditorDocumentRequestDto request, string defaultDbAlias)
        {
            try
            {
                if (string.IsNullOrWhiteSpace(defaultDbAlias))
                {
                    return Validation("defaultDbAlias", "DefaultDbAlias requerido");
                }

                if (request == null)
                {
                    return Validation("request", "Request requerido");
                }

                if (string.IsNullOrWhiteSpace(request.DocumentHtml))
                {
                    return Validation("documentHtml", "DocumentHtml requerido");
                }

                var now = DateTime.UtcNow;
                var entity = new RaEditorDocument
                {
                    DocumentId = request.DocumentId.GetValueOrDefault(0),
                    TemplateId = request.TemplateId,
                    TemplateVersion = request.TemplateVersion,
                    DocumentTitle = request.DocumentTitle,
                    FormatCode = "html",
                    DocumentHtml = request.DocumentHtml.Trim(),
                    StatusCode = string.IsNullOrWhiteSpace(request.StatusCode) ? "saved" : request.StatusCode.Trim(),
                    CreatedBy = request.CreatedBy,
                    UpdatedBy = string.IsNullOrWhiteSpace(request.UpdatedBy) ? request.CreatedBy : request.UpdatedBy,
                    CreatedAt = now,
                    UpdatedAt = now
                };

                var tableOptions = new QueryOptions
                {
                    TableName = "ra_editor_documents",
                    DefaultAlias = defaultDbAlias.Trim(),
                    EnableAudit = true
                };

                if (request.DocumentId.HasValue && request.DocumentId.Value > 0)
                {
                    var exists = await TryGetByIdAsync(request.DocumentId.Value, defaultDbAlias.Trim());
                    if (!exists.success || exists.data == null)
                    {
                        return new AppResponses<RaEditorDocument?>
                        {
                            success = false,
                            message = "Documento no encontrado",
                            data = null,
                            errors =
                            [
                                new AppError
                                {
                                    Type = "Validation",
                                    Field = "documentId",
                                    Message = "Documento no encontrado"
                                }
                            ]
                        };
                    }

                    var updateOptions = new QueryOptions
                    {
                        TableName = "ra_editor_documents",
                        Filters = new Dictionary<string, object>
                        {
                            ["DocumentId"] = request.DocumentId.Value
                        },
                        DefaultAlias = defaultDbAlias.Trim(),
                        EnableAudit = true
                    };

                    var updateResult = await _dapperCrudEngine.UpdateAsync(updateOptions, entity, "GuardaEditorDocumentRepository");
                    if (updateResult == null || !updateResult.Success)
                    {
                        return Error("Error actualizando documento", updateResult?.Message ?? "Sin respuesta de base de datos");
                    }

                    return await TryGetByIdAsync(request.DocumentId.Value, defaultDbAlias.Trim());
                }

                var insertResult = await _dapperCrudEngine.InsertAsync(tableOptions, entity, "GuardaEditorDocumentRepository", true);
                if (insertResult == null || !insertResult.Success)
                {
                    return Error("Error creando documento", insertResult?.Message ?? "Sin respuesta de base de datos");
                }

                var newId = insertResult.Data?.FirstOrDefault() ?? 0;
                if (newId <= 0)
                {
                    return Error("Error creando documento", "No se obtuvo DocumentId");
                }

                return await TryGetByIdAsync(newId, defaultDbAlias.Trim());
            }
            catch (Exception ex)
            {
                return new AppResponses<RaEditorDocument?>
                {
                    success = false,
                    message = "Inconsistencia general al guardar documento " + ex.Message,
                    data = null,
                    errors =
                    [
                        new AppError
                        {
                            Type = "Exception",
                            Field = "defaultDbAlias",
                            Message = ex.Message
                        }
                    ]
                };
            }
        }

        private async Task<AppResponses<RaEditorDocument?>> TryGetByIdAsync(long documentId, string defaultDbAlias)
        {
            try
            {
                var options = new QueryOptions
                {
                    TableName = "ra_editor_documents",
                    Filters = new Dictionary<string, object>
                    {
                        ["DocumentId"] = documentId
                    },
                    Limit = 1,
                    DefaultAlias = defaultDbAlias
                };

                var queryResult = await _dapperCrudEngine.GetAllAsync<RaEditorDocument>(options);
                if (queryResult == null || !queryResult.Success)
                {
                    return Error("Error consultando documento", queryResult?.Message ?? "Sin respuesta de base de datos");
                }

                var doc = queryResult.Data?.FirstOrDefault();
                if (doc == null)
                {
                    return new AppResponses<RaEditorDocument?>
                    {
                        success = false,
                        message = "Documento no encontrado",
                        data = null,
                        errors = []
                    };
                }

                return new AppResponses<RaEditorDocument?>
                {
                    success = true,
                    message = "YES",
                    data = doc,
                    errors = []
                };
            }
            catch (Exception ex)
            {
                return Error("Error consultando documento", ex.Message);
            }
        }

        private static AppResponses<RaEditorDocument?> Validation(string field, string message)
        {
            return new AppResponses<RaEditorDocument?>
            {
                success = false,
                message = message,
                data = null,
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

        private static AppResponses<RaEditorDocument?> Error(string message, string detail)
        {
            return new AppResponses<RaEditorDocument?>
            {
                success = false,
                message = message + ": " + detail,
                data = null,
                errors =
                [
                    new AppError
                    {
                        Type = "Solicitud",
                        Field = "defaultDbAlias",
                        Message = detail
                    }
                ]
            };
        }
    }
}
