using Dapper;
using MiApp.DTOs.DTOs.Errors;
using MiApp.DTOs.DTOs.Utilidades;
using MiApp.Models.Models.GestorDocumental.Editor;
using MiApp.Repository.Repositorio.DataAccess;
using System;
using System.Collections.Generic;
using System.Data;
using System.Linq;
using System.Threading.Tasks;

namespace MiApp.Repository.Repositorio.GestorDocumental.Editor
{
    public interface ILimpiezaEditorImagesRepository
    {
        Task<AppResponses<List<RaEditorDocumentImage>>> SolicitaImagenesHuerfanasAsync(int olderThanMinutes, int limit, string defaultDbAlias, IDbConnection? conn = null, IDbTransaction? trans = null);
        Task<AppResponses<int>> MarcaImagenesComoEliminadasAsync(List<long> imageIds, string defaultDbAlias, IDbConnection? conn = null, IDbTransaction? trans = null);
    }

    public sealed class LimpiezaEditorImagesRepository : ILimpiezaEditorImagesRepository
    {
        private readonly IDbConnectionFactory _dbConnectionFactory;

        public LimpiezaEditorImagesRepository(IDbConnectionFactory dbConnectionFactory)
        {
            _dbConnectionFactory = dbConnectionFactory;
        }

        public async Task<AppResponses<List<RaEditorDocumentImage>>> SolicitaImagenesHuerfanasAsync(int olderThanMinutes, int limit, string defaultDbAlias, IDbConnection? conn = null, IDbTransaction? trans = null)
        {
            if (string.IsNullOrWhiteSpace(defaultDbAlias)) return ValidationList("defaultDbAlias", "DefaultDbAlias requerido");
            if (olderThanMinutes < 0) return ValidationList("olderThanMinutes", "OlderThanMinutes inválido");
            if (limit < 0) return ValidationList("limit", "Limit inválido");

            bool isExternalConn = conn != null;
            IDbConnection? localConn = isExternalConn ? conn : null;

            try
            {
                if (!isExternalConn)
                {
                    localConn = await _dbConnectionFactory.GetOpenConnectionAsync(defaultDbAlias.Trim());
                }

                DateTime? cutoff = null;
                if (olderThanMinutes > 0)
                {
                    cutoff = DateTime.UtcNow.AddMinutes(-olderThanMinutes);
                }

                var limitSql = limit > 0 ? " LIMIT @limit" : string.Empty;

                var sql = $@"
SELECT
  i.ImageId,
  i.ImageUid,
  i.FileName,
  i.ContentType,
  i.FileSize,
  i.StorageTypeCode,
  i.ImageBytes,
  i.StoragePath,
  i.PublicUrl,
  i.CreatedBy,
  i.CreatedAt,
  i.DeletedAt
FROM ra_editor_document_images i
LEFT JOIN ra_editor_document_image_links l ON l.ImageId = i.ImageId
WHERE i.DeletedAt IS NULL
  AND l.ImageId IS NULL
  AND (@cutoff IS NULL OR i.CreatedAt IS NULL OR i.CreatedAt <= @cutoff)
ORDER BY i.ImageId ASC
{limitSql};
";

                var rows = (await localConn!.QueryAsync<RaEditorDocumentImage>(sql, new { cutoff, limit }, trans)).ToList();

                return new AppResponses<List<RaEditorDocumentImage>> { success = true, message = "OK", data = rows, errors = [] };
            }
            catch (Exception ex)
            {
                return new AppResponses<List<RaEditorDocumentImage>>
                {
                    success = false,
                    message = "Error consultando imágenes huérfanas",
                    data = [],
                    errors = [new AppError { Type = "Exception", Field = "orphans", Message = ex.Message }]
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

        public async Task<AppResponses<int>> MarcaImagenesComoEliminadasAsync(List<long> imageIds, string defaultDbAlias, IDbConnection? conn = null, IDbTransaction? trans = null)
        {
            if (string.IsNullOrWhiteSpace(defaultDbAlias)) return ValidationInt("defaultDbAlias", "DefaultDbAlias requerido");
            if (imageIds == null) return ValidationInt("imageIds", "ImageIds requerido");

            var cleaned = imageIds.Where(x => x > 0).Distinct().ToList();
            if (cleaned.Count == 0) return new AppResponses<int> { success = true, message = "OK", data = 0, errors = [] };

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

                const string sql = @"
UPDATE ra_editor_document_images
SET DeletedAt = @now
WHERE DeletedAt IS NULL
  AND ImageId IN @ids;
";

                var affected = await localConn!.ExecuteAsync(sql, new { now, ids = cleaned }, localTrans);

                if (!isExternalConn) localTrans!.Commit();

                return new AppResponses<int> { success = true, message = "OK", data = affected, errors = [] };
            }
            catch (Exception ex)
            {
                if (!isExternalConn) try { localTrans?.Rollback(); } catch { }

                return new AppResponses<int>
                {
                    success = false,
                    message = "Error marcando imágenes como eliminadas",
                    data = 0,
                    errors = [new AppError { Type = "Exception", Field = "mark", Message = ex.Message }]
                };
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

        private static AppResponses<int> ValidationInt(string field, string message) =>
            new AppResponses<int>
            {
                success = false,
                message = message,
                data = 0,
                errors = [new AppError { Type = "Validation", Field = field, Message = message }]
            };

        private static AppResponses<List<RaEditorDocumentImage>> ValidationList(string field, string message) =>
            new AppResponses<List<RaEditorDocumentImage>>
            {
                success = false,
                message = message,
                data = [],
                errors = [new AppError { Type = "Validation", Field = field, Message = message }]
            };
    }
}
