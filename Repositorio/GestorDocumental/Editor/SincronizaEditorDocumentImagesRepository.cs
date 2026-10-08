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
        Task<AppResponses<bool>> SincronizaAsync(long documentId, IReadOnlyCollection<string> imageUids, string defaultDbAlias, IDbConnection? conn = null, IDbTransaction? trans = null);
    }

    public sealed class SincronizaEditorDocumentImagesRepository : ISincronizaEditorDocumentImagesRepository
    {
        private readonly IDbConnectionFactory _dbConnectionFactory;

        public SincronizaEditorDocumentImagesRepository(IDbConnectionFactory dbConnectionFactory)
        {
            _dbConnectionFactory = dbConnectionFactory;
        }

        public async Task<AppResponses<bool>> SincronizaAsync(long documentId, IReadOnlyCollection<string> imageUids, string defaultDbAlias, IDbConnection? conn = null, IDbTransaction? trans = null)
        {
            if (documentId <= 0) return Validation("documentId", "DocumentId requerido");
            if (imageUids == null) return Validation("imageUids", "ImageUids requerido");
            if (string.IsNullOrWhiteSpace(defaultDbAlias)) return Validation("defaultDbAlias", "DefaultDbAlias requerido");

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

                var resolvedIds = await ResolveImageIdsAsync(localConn!, localTrans!, imageUids);
                if (!resolvedIds.success)
                {
                    if (!isExternalConn) localTrans!.Rollback();
                    return new AppResponses<bool> { success = false, message = resolvedIds.message, data = false, errors = resolvedIds.errors };
                }

                var desiredIds = resolvedIds.data ?? new List<long>();
                await DeleteObsoleteLinksAsync(localConn!, localTrans!, documentId, desiredIds);
                await InsertMissingLinksAsync(localConn!, localTrans!, documentId, desiredIds);

                if (!isExternalConn) localTrans!.Commit();
                return new AppResponses<bool> { success = true, message = "OK", data = true };
            }
            catch (Exception ex)
            {
                if (!isExternalConn) try { localTrans?.Rollback(); } catch { }
                return new AppResponses<bool> { success = false, message = "Error al sincronizar imagenes", data = false, errors = [new AppError { Type = "Exception", Field = "sync", Message = ex.Message }] };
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

        private static async Task<AppResponses<List<long>>> ResolveImageIdsAsync(IDbConnection conn, IDbTransaction trans, IReadOnlyCollection<string> imageUids)
        {
            if (imageUids.Count == 0) return new AppResponses<List<long>> { success = true, data = new List<long>() };
            var cleaned = imageUids.Where(u => !string.IsNullOrWhiteSpace(u)).Select(u => u.Trim()).Distinct(StringComparer.OrdinalIgnoreCase).ToList();
            if (cleaned.Count == 0) return new AppResponses<List<long>> { success = true, data = new List<long>() };
            const string sql = "SELECT image_uid AS ImageUid, image_id AS ImageId FROM ra_editor_document_images WHERE deleted_at IS NULL AND image_uid IN @uids";
            var rows = (await conn.QueryAsync<(string ImageUid, long ImageId)>(sql, new { uids = cleaned }, trans)).ToList();
            var byUid = rows.GroupBy(r => r.ImageUid, StringComparer.OrdinalIgnoreCase).ToDictionary(g => g.Key, g => g.First().ImageId, StringComparer.OrdinalIgnoreCase);
            var missing = cleaned.Where(u => !byUid.ContainsKey(u)).ToList();
            if (missing.Count > 0) return new AppResponses<List<long>> { success = false, message = "Existen ImageUids invalidos", errors = [new AppError { Type = "Validation", Field = "imageUids", Message = "No encontradas: " + string.Join(",", missing) }] };
            return new AppResponses<List<long>> { success = true, data = cleaned.Select(u => byUid[u]).ToList() };
        }

        private static Task DeleteObsoleteLinksAsync(IDbConnection conn, IDbTransaction trans, long documentId, IReadOnlyCollection<long> desiredIds)
        {
            string sql = desiredIds.Count == 0 ? "DELETE FROM ra_editor_document_image_links WHERE document_id = @documentId" : "DELETE FROM ra_editor_document_image_links WHERE document_id = @documentId AND image_id NOT IN @desired";
            return conn.ExecuteAsync(sql, new { documentId, desired = desiredIds.ToArray() }, trans);
        }

        private static async Task InsertMissingLinksAsync(IDbConnection conn, IDbTransaction trans, long documentId, IReadOnlyCollection<long> desiredIds)
        {
            if (desiredIds.Count == 0) return;
            const string sqlExisting = "SELECT image_id FROM ra_editor_document_image_links WHERE document_id = @documentId AND image_id IN @desired";
            var existing = (await conn.QueryAsync<long>(sqlExisting, new { documentId, desired = desiredIds.ToArray() }, trans)).ToHashSet();
            var missing = desiredIds.Where(id => !existing.Contains(id)).ToList();
            const string sqlInsert = "INSERT INTO ra_editor_document_image_links (document_id, image_id, created_at) VALUES (@documentId, @imageId, @createdAt)";
            var now = DateTime.UtcNow;
            foreach (var imageId in missing) await conn.ExecuteAsync(sqlInsert, new { documentId, imageId, createdAt = now }, trans);
        }

        private static AppResponses<bool> Validation(string field, string message) => new AppResponses<bool> { success = false, message = message, errors = [new AppError { Type = "Validation", Field = field, Message = message }] };
    }
}
