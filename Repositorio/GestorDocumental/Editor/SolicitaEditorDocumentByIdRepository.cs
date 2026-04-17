using Dapper;
using MiApp.DTOs.DTOs.Errors;
using MiApp.DTOs.DTOs.GestorDocumental.Editor;
using MiApp.DTOs.DTOs.Utilidades;
using MiApp.Repository.Repositorio.DataAccess;
using System;
using System.Data;
using System.Linq;
using System.Threading.Tasks;

namespace MiApp.Repository.Repositorio.GestorDocumental.Editor
{
    public interface ISolicitaEditorDocumentByIdRepository
    {
        Task<AppResponses<EditorDocumentDetailResponseDto?>> SolicitaByIdAsync(long documentId, string defaultDbAlias, IDbConnection? conn = null, IDbTransaction? trans = null);
    }

    public sealed class SolicitaEditorDocumentByIdRepository : ISolicitaEditorDocumentByIdRepository
    {
        private readonly IDbConnectionFactory _dbConnectionFactory;

        public SolicitaEditorDocumentByIdRepository(IDbConnectionFactory dbConnectionFactory)
        {
            _dbConnectionFactory = dbConnectionFactory;
        }

        public async Task<AppResponses<EditorDocumentDetailResponseDto?>> SolicitaByIdAsync(long documentId, string defaultDbAlias, IDbConnection? conn = null, IDbTransaction? trans = null)
        {
            if (documentId <= 0) return Validation("documentId", "DocumentId requerido");
            if (string.IsNullOrWhiteSpace(defaultDbAlias)) return Validation("defaultDbAlias", "DefaultDbAlias requerido");

            bool isExternalConn = conn != null;
            IDbConnection? localConn = isExternalConn ? conn : null;

            try
            {
                if (!isExternalConn)
                {
                    localConn = await _dbConnectionFactory.GetOpenConnectionAsync(defaultDbAlias.Trim());
                }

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

                var doc = await localConn!.QueryFirstOrDefaultAsync<EditorDocumentDetailResponseDto>(
                    sqlDoc,
                    new { documentId },
                    trans
                );
                if (doc == null)
                {
                    return new AppResponses<EditorDocumentDetailResponseDto?>
                    {
                        success = true,
                        message = "Sin resultados",
                        data = null,
                        errors = Array.Empty<object>()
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

                var images = (await localConn.QueryAsync<EditorDocumentImageResponseDto>(
                    sqlImages,
                    new { documentId },
                    trans
                )).ToList();

                doc.Images = images;

                return new AppResponses<EditorDocumentDetailResponseDto?>
                {
                    success = true,
                    message = "OK",
                    data = doc,
                    errors = Array.Empty<object>()
                };
            }
            catch (Exception ex)
            {
                return new AppResponses<EditorDocumentDetailResponseDto?>
                {
                    success = false,
                    message = "Inconsistencia general al consultar documento " + ex.Message,
                    data = null,
                    errors = new object[]
                    {
                        new AppError
                        {
                            Type = "Exception",
                            Field = "documentId",
                            Message = ex.Message
                        }
                    }
                };
            }
        }

        private static AppResponses<EditorDocumentDetailResponseDto?> Validation(string field, string message)
        {
            return new AppResponses<EditorDocumentDetailResponseDto?>
            {
                success = false,
                message = message,
                data = null,
                errors = new object[]
                {
                    new AppError
                    {
                        Type = "Validation",
                        Field = field,
                        Message = message
                    }
                }
            };
        }
    }
}


