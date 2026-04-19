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
    public interface ISolicitaEditorContextDefinitionRepository
    {
        Task<AppResponses<RaEditorContextDefinition?>> SolicitaPorContextCodeAsync(
            string contextCode,
            string defaultDbAlias,
            IDbConnection? conn = null,
            IDbTransaction? trans = null);
    }

    public sealed class SolicitaEditorContextDefinitionRepository : ISolicitaEditorContextDefinitionRepository
    {
        private readonly IDbConnectionFactory _dbConnectionFactory;

        public SolicitaEditorContextDefinitionRepository(IDbConnectionFactory dbConnectionFactory)
        {
            _dbConnectionFactory = dbConnectionFactory;
        }

        public async Task<AppResponses<RaEditorContextDefinition?>> SolicitaPorContextCodeAsync(
            string contextCode,
            string defaultDbAlias,
            IDbConnection? conn = null,
            IDbTransaction? trans = null)
        {
            if (string.IsNullOrWhiteSpace(defaultDbAlias)) return Validation("defaultDbAlias", "DefaultDbAlias requerido");
            if (string.IsNullOrWhiteSpace(contextCode)) return Validation("contextCode", "ContextCode requerido");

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
  context_definition_id AS ContextDefinitionId,
  context_code AS ContextCode,
  entity_name AS EntityName,
  relation_type AS RelationType,
  module_name AS ModuleName,
  description AS Description,
  is_active AS IsActive,
  allow_multiple_documents AS AllowMultipleDocuments,
  allow_multiple_contexts_per_document AS AllowMultipleContextsPerDocument,
  requires_unique_entity AS RequiresUniqueEntity,
  created_by AS CreatedBy,
  created_at AS CreatedAt
FROM ra_editor_context_definitions
WHERE context_code = @contextCode
  AND is_active = 1
LIMIT 1;";

                var definition = await localConn!.QueryFirstOrDefaultAsync<RaEditorContextDefinition>(sql, new { contextCode = contextCode.Trim() }, trans);
                if (definition == null)
                {
                    return new AppResponses<RaEditorContextDefinition?>
                    {
                        success = false,
                        message = "ContextCode no existe o está inactivo",
                        data = null,
                        errors =
                        [
                            new AppError { Type = "Validation", Field = "contextCode", Message = "ContextCode no existe o está inactivo" }
                        ]
                    };
                }

                return new AppResponses<RaEditorContextDefinition?> { success = true, message = "YES", data = definition, errors = [] };
            }
            catch (Exception ex)
            {
                return Error("Error consultando catálogo de contextos", ex.Message);
            }
            finally
            {
                if (!isExternalConn)
                {
                    localConn?.Dispose();
                }
            }
        }

        private static AppResponses<RaEditorContextDefinition?> Validation(string field, string message)
            => new AppResponses<RaEditorContextDefinition?>
            {
                success = false,
                message = message,
                data = null,
                errors =
                [
                    new AppError { Type = "Validation", Field = field, Message = message }
                ]
            };

        private static AppResponses<RaEditorContextDefinition?> Error(string message, string detail)
            => new AppResponses<RaEditorContextDefinition?>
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
