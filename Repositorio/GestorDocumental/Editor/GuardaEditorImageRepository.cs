using MiApp.DTOs.DTOs.Errors;
using MiApp.DTOs.DTOs.Utilidades;
using MiApp.Models.Models.GestorDocumental.Editor;
using MiApp.Repository.DataAccess;

namespace MiApp.Repository.Repositorio.GestorDocumental.Editor
{
    public interface IGuardaEditorImageRepository
    {
        Task<AppResponses<RaEditorDocumentImage?>> GuardaEditorImageAsync(RaEditorDocumentImage entity, string defaultDbAlias);
    }

    public sealed class GuardaEditorImageRepository : IGuardaEditorImageRepository
    {
        private readonly IDapperCrudEngine _dapperCrudEngine;

        public GuardaEditorImageRepository(IDapperCrudEngine dapperCrudEngine)
        {
            _dapperCrudEngine = dapperCrudEngine;
        }

        public async Task<AppResponses<RaEditorDocumentImage?>> GuardaEditorImageAsync(RaEditorDocumentImage entity, string defaultDbAlias)
        {
            try
            {
                if (string.IsNullOrWhiteSpace(defaultDbAlias))
                {
                    return Validation("defaultDbAlias", "DefaultDbAlias requerido");
                }

                if (entity == null)
                {
                    return Validation("entity", "Entity requerida");
                }

                if (entity.ImageBytes == null || entity.
                    ImageBytes.Length == 0)
                {
                    return Validation("file", "Archivo requerido");
                }

                var insertOptions = new QueryOptions
                {
                    TableName = "ra_editor_document_images",
                    MapColumnAttributes = true,
                    DefaultAlias = defaultDbAlias.Trim(),
                    EnableAudit = true
                };

                var insertResult = await _dapperCrudEngine.InsertAsync(insertOptions, entity, "GuardaEditorImageRepository", true);
                if (insertResult == null || !insertResult.Success)
                {
                    return Error("Error guardando imagen", insertResult?.Message ?? "Sin respuesta de base de datos");
                }

                var newId = insertResult.Data?.FirstOrDefault() ?? 0;
                if (newId <= 0)
                {
                    return Error("Error guardando imagen", "No se obtuvo ImageId");
                }

                return await TryGetByIdAsync(newId, defaultDbAlias.Trim());
            }
            catch (Exception ex)
            {
                return new AppResponses<RaEditorDocumentImage?>
                {
                    success = false,
                    message = "Inconsistencia general al guardar imagen " + ex.Message,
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

        private async Task<AppResponses<RaEditorDocumentImage?>> TryGetByIdAsync(long imageId, string defaultDbAlias)
        {
            var options = new QueryOptions
            {
                TableName = "ra_editor_document_images",
                MapColumnAttributes = true,
                Filters = new Dictionary<string, object>
                {
                    ["image_id"] = imageId
                },
                Limit = 1,
                DefaultAlias = defaultDbAlias
            };

            var queryResult = await _dapperCrudEngine.GetAllAsync<RaEditorDocumentImage>(options);
            if (queryResult == null || !queryResult.Success)
            {
                return Error("Error consultando imagen", queryResult?.Message ?? "Sin respuesta de base de datos");
            }

            var img = queryResult.Data?.FirstOrDefault();
            if (img == null)
            {
                return new AppResponses<RaEditorDocumentImage?>
                {
                    success = false,
                    message = "Imagen no encontrada",
                    data = null,
                    errors = []
                };
            }

            return new AppResponses<RaEditorDocumentImage?>
            {
                success = true,
                message = "YES",
                data = img,
                errors = []
            };
        }

        private static AppResponses<RaEditorDocumentImage?> Validation(string field, string message)
        {
            return new AppResponses<RaEditorDocumentImage?>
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

        private static AppResponses<RaEditorDocumentImage?> Error(string message, string detail)
        {
            return new AppResponses<RaEditorDocumentImage?>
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
