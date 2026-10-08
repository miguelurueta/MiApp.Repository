using Dapper;
using MiApp.DTOs.DTOs.Errors;
using MiApp.DTOs.DTOs.Utilidades;
using MiApp.Models.Models.GestorDocumental.Editor;
using MiApp.Repository.Repositorio.DataAccess;
using System;
using System.Data;
using System.Threading.Tasks;

namespace MiApp.Repository.Repositorio.GestorDocumental.Editor
{
    public interface IGuardaEditorDocumentContextRepository
    {
        Task<AppResponses<RaEditorDocumentContext?>> GuardaEditorDocumentContextAsync(
            long documentId,
            long contextDefinitionId,
            long entityId,
            string? createdBy,
            string defaultDbAlias,
            IDbConnection? conn = null,
            IDbTransaction? trans = null);

        Task<AppResponses<RaEditorDocumentContext?>> TryGetActiveByEntityAsync(
            long contextDefinitionId,
            long entityId,
            string defaultDbAlias,
            IDbConnection? conn = null,
            IDbTransaction? trans = null);

        Task<AppResponses<RaEditorDocumentContext?>> TryGetActiveByDocumentAndDefinitionAsync(
            long documentId,
            long contextDefinitionId,
            string defaultDbAlias,
            IDbConnection? conn = null,
            IDbTransaction? trans = null);
    }

    public sealed class GuardaEditorDocumentContextRepository : IGuardaEditorDocumentContextRepository
    {
        private readonly IDbConnectionFactory _dbConnectionFactory;

        public GuardaEditorDocumentContextRepository(IDbConnectionFactory dbConnectionFactory)
        {
            _dbConnectionFactory = dbConnectionFactory;
        }

        public async Task<AppResponses<RaEditorDocumentContext?>> GuardaEditorDocumentContextAsync(
            long documentId,
            long contextDefinitionId,
            long entityId,
            string? createdBy,
            string defaultDbAlias,
            IDbConnection? conn = null,
            IDbTransaction? trans = null)
        {
            if (string.IsNullOrWhiteSpace(defaultDbAlias)) return Validation("defaultDbAlias", "DefaultDbAlias requerido");
            if (documentId <= 0) return Validation("documentId", "DocumentId requerido");
            if (contextDefinitionId <= 0) return Validation("contextDefinitionId", "ContextDefinitionId requerido");
            if (entityId <= 0) return Validation("entityId", "EntityId requerido");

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

                var docExists = await localConn!.ExecuteScalarAsync<long>(
                    "SELECT 1 FROM ra_editor_documents WHERE document_id = @documentId LIMIT 1;",
                    new { documentId },
                    localTrans);

                if (docExists != 1)
                {
                    if (!isExternalConn) localTrans!.Rollback();
                    return Error("Documento no existe", "ID: " + documentId);
                }

                var existing = await TryGetActiveInternalAsync(documentId, contextDefinitionId, entityId, localConn!, localTrans);
                if (existing != null)
                {
                    if (!isExternalConn) localTrans!.Commit();
                    return new AppResponses<RaEditorDocumentContext?> { success = true, message = "YES", data = existing, errors = [] };
                }

                var now = DateTime.UtcNow;
                const string sqlInsert = @"
INSERT INTO ra_editor_document_context
(
  document_id,
  context_definition_id,
  entity_id,
  is_active,
  created_by,
  created_at
)
VALUES
(
  @documentId,
  @contextDefinitionId,
  @entityId,
  1,
  @createdBy,
  @createdAt
);
SELECT LAST_INSERT_ID();";

                var newId = await localConn!.ExecuteScalarAsync<long>(sqlInsert, new
                {
                    documentId,
                    contextDefinitionId,
                    entityId,
                    createdBy,
                    createdAt = now
                }, localTrans);

                var inserted = await TryGetByIdAsync(newId, localConn!, localTrans!);
                if (!inserted.success)
                {
                    if (!isExternalConn) localTrans!.Rollback();
                    return inserted;
                }

                if (!isExternalConn) localTrans!.Commit();
                return inserted;
            }
            catch (Exception ex)
            {
                if (!isExternalConn) try { localTrans?.Rollback(); } catch { }
                return Error("Inconsistencia al guardar contexto", ex.Message);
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

        public async Task<AppResponses<RaEditorDocumentContext?>> TryGetActiveByEntityAsync(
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

                const string sql = @"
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
LIMIT 1;";

                var row = await localConn!.QueryFirstOrDefaultAsync<RaEditorDocumentContext>(sql, new { contextDefinitionId, entityId }, trans);
                return new AppResponses<RaEditorDocumentContext?> { success = true, message = "YES", data = row, errors = [] };
            }
            catch (Exception ex)
            {
                return Error("Error consultando contexto por entidad", ex.Message);
            }
            finally
            {
                if (!isExternalConn)
                {
                    localConn?.Dispose();
                }
            }
        }

        public async Task<AppResponses<RaEditorDocumentContext?>> TryGetActiveByDocumentAndDefinitionAsync(
            long documentId,
            long contextDefinitionId,
            string defaultDbAlias,
            IDbConnection? conn = null,
            IDbTransaction? trans = null)
        {
            if (string.IsNullOrWhiteSpace(defaultDbAlias)) return Validation("defaultDbAlias", "DefaultDbAlias requerido");
            if (documentId <= 0) return Validation("documentId", "DocumentId requerido");
            if (contextDefinitionId <= 0) return Validation("contextDefinitionId", "ContextDefinitionId requerido");

            bool isExternalConn = conn != null;
            IDbConnection? localConn = isExternalConn ? conn : null;

            try
            {
                if (!isExternalConn)
                {
                    localConn = await _dbConnectionFactory.GetOpenConnectionAsync(defaultDbAlias.Trim());
                }

                const string sql = @"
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
WHERE document_id = @documentId
  AND context_definition_id = @contextDefinitionId
  AND is_active = 1
LIMIT 1;";

                var row = await localConn!.QueryFirstOrDefaultAsync<RaEditorDocumentContext>(sql, new { documentId, contextDefinitionId }, trans);
                return new AppResponses<RaEditorDocumentContext?> { success = true, message = "YES", data = row, errors = [] };
            }
            catch (Exception ex)
            {
                return Error("Error consultando contexto por documento", ex.Message);
            }
            finally
            {
                if (!isExternalConn)
                {
                    localConn?.Dispose();
                }
            }
        }

        private static async Task<RaEditorDocumentContext?> TryGetActiveInternalAsync(long documentId, long contextDefinitionId, long entityId, IDbConnection conn, IDbTransaction? trans)
        {
            const string sql = @"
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
WHERE document_id = @documentId
  AND context_definition_id = @contextDefinitionId
  AND entity_id = @entityId
  AND is_active = 1
LIMIT 1;";

            return await conn.QueryFirstOrDefaultAsync<RaEditorDocumentContext>(sql, new { documentId, contextDefinitionId, entityId }, trans);
        }

        private static async Task<AppResponses<RaEditorDocumentContext?>> TryGetByIdAsync(long contextId, IDbConnection conn, IDbTransaction trans)
        {
            const string sql = @"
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
WHERE context_id = @contextId
LIMIT 1;";

            var ctx = await conn.QueryFirstOrDefaultAsync<RaEditorDocumentContext>(sql, new { contextId }, trans);
            if (ctx == null) return Error("Contexto no encontrado", "ID: " + contextId);

            return new AppResponses<RaEditorDocumentContext?> { success = true, message = "YES", data = ctx, errors = [] };
        }

        private static AppResponses<RaEditorDocumentContext?> Validation(string field, string message)
            => new AppResponses<RaEditorDocumentContext?>
            {
                success = false,
                message = message,
                data = null,
                errors =
                [
                    new AppError { Type = "Validation", Field = field, Message = message }
                ]
            };

        private static AppResponses<RaEditorDocumentContext?> Error(string message, string detail)
            => new AppResponses<RaEditorDocumentContext?>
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
