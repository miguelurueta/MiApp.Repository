using Dapper;
using MiApp.DTOs.DTOs.Errors;
using MiApp.DTOs.DTOs.GestorDocumental.Editor;
using MiApp.DTOs.DTOs.Utilidades;
using MiApp.Models.Models.GestorDocumental.Editor;
using MiApp.Repository.Repositorio.DataAccess;
using System;
using System.Data;
using System.Linq;
using System.Threading.Tasks;

namespace MiApp.Repository.Repositorio.GestorDocumental.Editor
{
    public interface ISolicitaEditorDocumentByContextRepository
    {
        Task<AppResponses<EditorDocumentDetailByContextResponseDto?>> SolicitaEditorDocumentByContextAsync(
            long contextDefinitionId,
            long entityId,
            string defaultDbAlias,
            IDbConnection? conn = null,
            IDbTransaction? trans = null);

        Task<AppResponses<long>> CountActiveByContextAsync(
            long contextDefinitionId,
            long entityId,
            string defaultDbAlias,
            IDbConnection? conn = null,
            IDbTransaction? trans = null);
    }

    public sealed class SolicitaEditorDocumentByContextRepository : ISolicitaEditorDocumentByContextRepository
    {
        private readonly IDbConnectionFactory _dbConnectionFactory;

        public SolicitaEditorDocumentByContextRepository(IDbConnectionFactory dbConnectionFactory)
        {
            _dbConnectionFactory = dbConnectionFactory;
        }

        public async Task<AppResponses<EditorDocumentDetailByContextResponseDto?>> SolicitaEditorDocumentByContextAsync(
            long contextDefinitionId,
            long entityId,
            string defaultDbAlias,
            IDbConnection? conn = null,
            IDbTransaction? trans = null)
        {
            if (string.IsNullOrWhiteSpace(defaultDbAlias)) return Validation("defaultDbAlias", "DefaultDbAlias requerido");
            if (contextDefinitionId <= 0) return Validation("contextDefinitionId", "ContextDefinitionId requerido");
            if (entityId <= 0) return Validation("entityId", "EntityId requerido");

            bool isExternalConn = conn != null;
            IDbConnection? localConn = isExternalConn ? conn : null;

            try
            {
                if (!isExternalConn)
                {
                    localConn = await _dbConnectionFactory.GetOpenConnectionAsync(defaultDbAlias.Trim());
                }

                const string sqlCtx = @"
SELECT
  context_id AS ContextId,
  document_id AS DocumentId,
  context_definition_id AS ContextDefinitionId,
  entity_id AS EntityId,
  is_active AS IsActive,
  created_by AS CreatedBy,
  created_at AS CreatedAt,
  deactivated_by AS DeactivatedBy,
  deactivated_at AS DeactivatedAt
FROM ra_editor_document_context
WHERE context_definition_id = @contextDefinitionId
  AND entity_id = @entityId
  AND is_active = 1
ORDER BY created_at DESC, context_id DESC
LIMIT 1;";

                var ctx = await localConn!.QueryFirstOrDefaultAsync<RaEditorDocumentContext>(sqlCtx, new { contextDefinitionId, entityId }, trans);
                if (ctx == null)
                {
                    return new AppResponses<EditorDocumentDetailByContextResponseDto?>
                    {
                        success = true,
                        message = "Sin resultados",
                        data = null,
                        errors = Array.Empty<object>()
                    };
                }

                var documentId = ctx.DocumentId;

                const string sqlDoc = @"
SELECT
  document_id AS DocumentId,
  template_id AS TemplateId,
  template_version AS TemplateVersion,
  document_title AS DocumentTitle,
  format_code AS FormatCode,
  document_html AS DocumentHtml,
  status_code AS StatusCode,
  created_by AS CreatedBy,
  updated_by AS UpdatedBy,
  created_at AS CreatedAt,
  updated_at AS UpdatedAt
FROM ra_editor_documents
WHERE document_id = @documentId
LIMIT 1;";

                var doc = await localConn.QueryFirstOrDefaultAsync<EditorDocumentDetailByContextResponseDto>(sqlDoc, new { documentId }, trans);
                if (doc == null)
                {
                    return new AppResponses<EditorDocumentDetailByContextResponseDto?>
                    {
                        success = false,
                        message = "Inconsistencia: existe contexto activo pero el documento no existe",
                        data = null,
                        errors =
                        [
                            new AppError { Type = "Error", Field = "documentId", Message = "No existe document_id=" + documentId }
                        ]
                    };
                }

                const string sqlImages = @"
SELECT
  i.image_id AS ImageId,
  i.image_uid AS ImageUid,
  i.file_name AS FileName,
  i.content_type AS ContentType,
  i.file_size AS FileSize,
  i.storage_path AS StoragePath
FROM ra_editor_document_image_links l
JOIN ra_editor_document_images i ON i.image_id = l.image_id
WHERE l.document_id = @documentId
  AND i.deleted_at IS NULL
ORDER BY i.image_id;";

                var images = (await localConn.QueryAsync<EditorDocumentImageResponseDto>(sqlImages, new { documentId }, trans)).ToList();
                doc.Images = images;

                // Context parcial: el Service lo enriquece con datos del catálogo (ContextCode/EntityName/RelationType).
                doc.Context = new EditorDocumentContextResponseDto
                {
                    ContextId = ctx.ContextId,
                    ContextDefinitionId = ctx.ContextDefinitionId,
                    ContextCode = string.Empty,
                    EntityName = string.Empty,
                    RelationType = string.Empty,
                    EntityId = ctx.EntityId
                };

                return new AppResponses<EditorDocumentDetailByContextResponseDto?>
                {
                    success = true,
                    message = "OK",
                    data = doc,
                    errors = Array.Empty<object>()
                };
            }
            catch (Exception ex)
            {
                return new AppResponses<EditorDocumentDetailByContextResponseDto?>
                {
                    success = false,
                    message = "Inconsistencia general al consultar documento por contexto " + ex.Message,
                    data = null,
                    errors =
                    [
                        new AppError { Type = "Exception", Field = "contextCode", Message = ex.Message }
                    ]
                };
            }
            finally
            {
                if (!isExternalConn)
                {
                    localConn?.Dispose();
                }
            }
        }

        public async Task<AppResponses<long>> CountActiveByContextAsync(
            long contextDefinitionId,
            long entityId,
            string defaultDbAlias,
            IDbConnection? conn = null,
            IDbTransaction? trans = null)
        {
            if (string.IsNullOrWhiteSpace(defaultDbAlias)) return ValidationCount("defaultDbAlias", "DefaultDbAlias requerido");
            if (contextDefinitionId <= 0) return ValidationCount("contextDefinitionId", "ContextDefinitionId requerido");
            if (entityId <= 0) return ValidationCount("entityId", "EntityId requerido");

            bool isExternalConn = conn != null;
            IDbConnection? localConn = isExternalConn ? conn : null;

            try
            {
                if (!isExternalConn)
                {
                    localConn = await _dbConnectionFactory.GetOpenConnectionAsync(defaultDbAlias.Trim());
                }

                const string sql = @"
SELECT COUNT(1)
FROM ra_editor_document_context
WHERE context_definition_id = @contextDefinitionId
  AND entity_id = @entityId
  AND is_active = 1;";

                var count = await localConn!.ExecuteScalarAsync<long>(sql, new { contextDefinitionId, entityId }, trans);
                return new AppResponses<long> { success = true, message = "OK", data = count, errors = Array.Empty<object>() };
            }
            catch (Exception ex)
            {
                return new AppResponses<long>
                {
                    success = false,
                    message = "Error contando documentos por contexto: " + ex.Message,
                    data = 0,
                    errors =
                    [
                        new AppError { Type = "Exception", Field = "contextDefinitionId", Message = ex.Message }
                    ]
                };
            }
            finally
            {
                if (!isExternalConn)
                {
                    localConn?.Dispose();
                }
            }
        }

        private static AppResponses<long> ValidationCount(string field, string message)
        {
            return new AppResponses<long>
            {
                success = false,
                message = message,
                data = 0,
                errors =
                [
                    new AppError { Type = "Validation", Field = field, Message = message }
                ]
            };
        }
        private static AppResponses<EditorDocumentDetailByContextResponseDto?> Validation(string field, string message)
        {
            return new AppResponses<EditorDocumentDetailByContextResponseDto?>
            {
                success = false,
                message = message,
                data = null,
                errors =
                [
                    new AppError { Type = "Validation", Field = field, Message = message }
                ]
            };
        }
    }
}
