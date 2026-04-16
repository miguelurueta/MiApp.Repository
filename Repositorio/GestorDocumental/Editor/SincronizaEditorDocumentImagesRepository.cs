using Dapper;
using MiApp.DTOs.DTOs.Errors;
using MiApp.DTOs.DTOs.Utilidades;
using MiApp.Repository.Repositorio.DataAccess;
using System;
using System.Collections.Generic;
using System.Data;
using System.Linq;
using System.Threading.Tasks;

namespace MiApp.Repository.Repositorio.GestorDocumental.Editor
{
    public interface ISincronizaEditorDocumentImagesRepository
    {
        Task<AppResponses<bool>> SincronizaAsync(long documentId, IReadOnlyCollection<string> imageUids, string defaultDbAlias);
    }

    public sealed class SincronizaEditorDocumentImagesRepository : ISincronizaEditorDocumentImagesRepository
    {
        private readonly IDbConnectionFactory _dbConnectionFactory;

        public SincronizaEditorDocumentImagesRepository(IDbConnectionFactory dbConnectionFactory)
        {
            _dbConnectionFactory = dbConnectionFactory;
        }

        public async Task<AppResponses<bool>> SincronizaAsync(long documentId, IReadOnlyCollection<string> imageUids, string defaultDbAlias)
        {
            if (documentId <= 0) return Validation("documentId", "DocumentId requerido");
            if (imageUids == null) return Validation("imageUids", "ImageUids requerido");
            if (string.IsNullOrWhiteSpace(defaultDbAlias)) return Validation("defaultDbAlias", "DefaultDbAlias requerido");

            IDbConnection? conn = null;
            IDbTransaction? trans = null;

            try
            {
                conn = await _dbConnectionFactory.GetOpenConnectionAsync(defaultDbAlias.Trim());
                trans = conn.BeginTransaction();

                var resolvedIds = await ResolveImageIdsAsync(conn, trans, imageUids);
                if (!resolvedIds.success)
                {
                    trans.Rollback();
                    return new AppResponses<bool>
                    {
                        success = false,
                        message = resolvedIds.message,
                        data = false,
                        errors = resolvedIds.errors
                    };
                }

                var desiredIds = resolvedIds.data ?? new List<long>();

                await DeleteObsoleteLinksAsync(conn, trans, documentId, desiredIds);
                await InsertMissingLinksAsync(conn, trans, documentId, desiredIds);

                trans.Commit();
                return new AppResponses<bool> { success = true, message = "OK", data = true, errors = [] };
            }
            catch (Exception ex)
            {
                try { trans?.Rollback(); } catch { }

                return new AppResponses<bool>
                {
                    success = false,
                    message = "Error al sincronizar imagenes del documento",
                    data = false,
                    errors =
                    [
                        new AppError { Type = "Exception", Field = "sync", Message = ex.Message }
                    ]
                };
            }
            finally
            {
                trans?.Dispose();
                conn?.Dispose();
            }
        }

        private static async Task<AppResponses<List<long>>> ResolveImageIdsAsync(
            IDbConnection conn,
            IDbTransaction trans,
            IReadOnlyCollection<string> imageUids)
        {
            if (imageUids.Count == 0)
            {
                return new AppResponses<List<long>> { success = true, message = "OK", data = new List<long>(), errors = [] };
            }

            var cleaned = imageUids
                .Where(u => !string.IsNullOrWhiteSpace(u))
                .Select(u => u.Trim())
                .Distinct(StringComparer.OrdinalIgnoreCase)
                .ToList();

            if (cleaned.Count == 0)
            {
                return new AppResponses<List<long>> { success = true, message = "OK", data = new List<long>(), errors = [] };
            }

            const string sql = """
                SELECT ImageUid, ImageId
                FROM ra_editor_document_images
                WHERE DeletedAt IS NULL
                  AND ImageUid IN @uids;
                """;

            var rows = (await conn.QueryAsync<(string ImageUid, long ImageId)>(sql, new { uids = cleaned }, trans)).ToList();
            var byUid = rows
                .GroupBy(r => r.ImageUid, StringComparer.OrdinalIgnoreCase)
                .ToDictionary(g => g.Key, g => g.First().ImageId, StringComparer.OrdinalIgnoreCase);

            var missing = cleaned.Where(u => !byUid.ContainsKey(u)).ToList();
            if (missing.Count > 0)
            {
                return new AppResponses<List<long>>
                {
                    success = false,
                    message = "Existen ImageUids invalidos o eliminados",
                    data = null,
                    errors =
                    [
                        new AppError
                        {
                            Type = "Validation",
                            Field = "imageUids",
                            Message = "No encontradas: " + string.Join(",", missing)
                        }
                    ]
                };
            }

            return new AppResponses<List<long>>
            {
                success = true,
                message = "OK",
                data = cleaned.Select(u => byUid[u]).ToList(),
                errors = []
            };
        }

        private static Task<int> DeleteObsoleteLinksAsync(IDbConnection conn, IDbTransaction trans, long documentId, IReadOnlyCollection<long> desiredIds)
        {
            if (desiredIds.Count == 0)
            {
                const string sqlAll = """
                    DELETE FROM ra_editor_document_image_links
                    WHERE DocumentId = @documentId;
                    """;
                return conn.ExecuteAsync(sqlAll, new { documentId }, trans);
            }

            const string sql = """
                DELETE FROM ra_editor_document_image_links
                WHERE DocumentId = @documentId
                  AND ImageId NOT IN @desired;
                """;

            return conn.ExecuteAsync(sql, new { documentId, desired = desiredIds.ToArray() }, trans);
        }

        private static async Task InsertMissingLinksAsync(IDbConnection conn, IDbTransaction trans, long documentId, IReadOnlyCollection<long> desiredIds)
        {
            if (desiredIds.Count == 0)
            {
                return;
            }

            const string sqlExisting = """
                SELECT ImageId
                FROM ra_editor_document_image_links
                WHERE DocumentId = @documentId
                  AND ImageId IN @desired;
                """;

            var existing = (await conn.QueryAsync<long>(sqlExisting, new { documentId, desired = desiredIds.ToArray() }, trans)).ToHashSet();
            var missing = desiredIds.Where(id => !existing.Contains(id)).ToList();
            if (missing.Count == 0)
            {
                return;
            }

            const string sqlInsert = """
                INSERT INTO ra_editor_document_image_links (DocumentId, ImageId, CreatedAt)
                VALUES (@documentId, @imageId, @createdAt);
                """;

            var now = DateTime.UtcNow;
            foreach (var imageId in missing)
            {
                await conn.ExecuteAsync(sqlInsert, new { documentId, imageId, createdAt = now }, trans);
            }
        }

        private static AppResponses<bool> Validation(string field, string message)
        {
            return new AppResponses<bool>
            {
                success = false,
                message = message,
                data = false,
                errors =
                [
                    new AppError { Type = "Validation", Field = field, Message = message }
                ]
            };
        }
    }
}
