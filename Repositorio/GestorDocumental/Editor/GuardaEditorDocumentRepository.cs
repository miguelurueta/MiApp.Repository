using Dapper;
using MiApp.DTOs.DTOs.Errors;
using MiApp.DTOs.DTOs.GestorDocumental.Editor;
using MiApp.DTOs.DTOs.Utilidades;
using MiApp.Models.Models.GestorDocumental.Editor;
using MiApp.Repository.Repositorio.DataAccess;
using System;
using System.Data;
using System.Threading.Tasks;

namespace MiApp.Repository.Repositorio.GestorDocumental.Editor
{
    public interface IGuardaEditorDocumentRepository
    {
        Task<AppResponses<RaEditorDocument?>> GuardaEditorDocumentAsync(GuardaEditorDocumentRequestDto request, string defaultDbAlias, IDbConnection? conn = null, IDbTransaction? trans = null);
    }

    public sealed class GuardaEditorDocumentRepository : IGuardaEditorDocumentRepository
    {
        private readonly IDbConnectionFactory _dbConnectionFactory;

        public GuardaEditorDocumentRepository(IDbConnectionFactory dbConnectionFactory)
        {
            _dbConnectionFactory = dbConnectionFactory;
        }

        public async Task<AppResponses<RaEditorDocument?>> GuardaEditorDocumentAsync(GuardaEditorDocumentRequestDto request, string defaultDbAlias, IDbConnection? conn = null, IDbTransaction? trans = null)
        {
            if (string.IsNullOrWhiteSpace(defaultDbAlias)) return Validation("defaultDbAlias", "DefaultDbAlias requerido");
            if (request == null) return Validation("request", "Request requerido");
            if (string.IsNullOrWhiteSpace(request.DocumentHtml)) return Validation("documentHtml", "DocumentHtml requerido");

            bool isExternalConn = conn != null;
            IDbConnection? localConn = isExternalConn ? conn : null;
            IDbTransaction? localTrans = isExternalConn ? trans : null;

            try
            {
                if (!isExternalConn)
                {
                    localConn = await _dbConnectionFactory.GetOpenConnectionAsync(defaultDbAlias.Trim());
                    localTrans = localConn.BeginTransaction();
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
                    UpdatedAt = now
                };

                long documentId;

                if (entity.DocumentId > 0)
                {
                    const string sqlUpdate = @"
UPDATE ra_editor_documents
SET
  TemplateId = @TemplateId,
  TemplateVersion = @TemplateVersion,
  DocumentTitle = @DocumentTitle,
  DocumentHtml = @DocumentHtml,
  StatusCode = @StatusCode,
  UpdatedBy = @UpdatedBy,
  UpdatedAt = @UpdatedAt
WHERE DocumentId = @DocumentId;";

                    var rows = await localConn!.ExecuteAsync(sqlUpdate, entity, localTrans);
                    if (rows <= 0)
                    {
                        if (!isExternalConn) localTrans!.Rollback();
                        return Error("Documento no existe para actualizar", "ID: " + entity.DocumentId);
                    }

                    documentId = entity.DocumentId;
                }
                else
                {
                    entity.CreatedAt = now;

                    const string sqlInsert = @"
INSERT INTO ra_editor_documents
(
  TemplateId,
  TemplateVersion,
  DocumentTitle,
  FormatCode,
  DocumentHtml,
  StatusCode,
  CreatedBy,
  UpdatedBy,
  CreatedAt,
  UpdatedAt
)
VALUES
(
  @TemplateId,
  @TemplateVersion,
  @DocumentTitle,
  @FormatCode,
  @DocumentHtml,
  @StatusCode,
  @CreatedBy,
  @UpdatedBy,
  @CreatedAt,
  @UpdatedAt
);
SELECT LAST_INSERT_ID();";

                    documentId = await localConn!.ExecuteScalarAsync<long>(sqlInsert, entity, localTrans);
                }

                var fetched = await TryGetByIdAsync(documentId, localConn!, localTrans!);
                if (!fetched.success || fetched.data == null)
                {
                    if (!isExternalConn) localTrans!.Rollback();
                    return fetched;
                }

                if (!isExternalConn) localTrans!.Commit();
                return fetched;
            }
            catch (Exception ex)
            {
                if (!isExternalConn) try { localTrans?.Rollback(); } catch { }
                return Error("Inconsistencia al guardar documento", ex.Message);
            }
            finally
            {
                if (!isExternalConn)
                {
                    localTrans?.Dispose();
                    localConn?.Dispose();
                }
            }
        }

        private static async Task<AppResponses<RaEditorDocument?>> TryGetByIdAsync(long documentId, IDbConnection conn, IDbTransaction trans)
        {
            const string sql = @"
SELECT
  DocumentId,
  TemplateId,
  TemplateVersion,
  DocumentTitle,
  FormatCode,
  DocumentHtml,
  StatusCode,
  CreatedBy,
  UpdatedBy,
  CreatedAt,
  UpdatedAt
FROM ra_editor_documents
WHERE DocumentId = @documentId
LIMIT 1;";

            var doc = await conn.QueryFirstOrDefaultAsync<RaEditorDocument>(sql, new { documentId }, trans);
            if (doc == null) return Error("Documento no encontrado", "ID: " + documentId);

            return new AppResponses<RaEditorDocument?> { success = true, message = "YES", data = doc, errors = [] };
        }

        private static AppResponses<RaEditorDocument?> Validation(string field, string message)
            => new AppResponses<RaEditorDocument?>
            {
                success = false,
                message = message,
                data = null,
                errors =
                [
                    new AppError { Type = "Validation", Field = field, Message = message }
                ]
            };

        private static AppResponses<RaEditorDocument?> Error(string message, string detail)
            => new AppResponses<RaEditorDocument?>
            {
                success = false,
                message = message,
                data = null,
                errors =
                [
                    new AppError { Type = "Error", Field = "System", Message = detail }
                ]
            };
    }
}
