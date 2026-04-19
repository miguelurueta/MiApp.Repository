using Dapper;
using MiApp.DTOs.DTOs.Errors;
using MiApp.DTOs.DTOs.Utilidades;
using MiApp.Repository.Repositorio.DataAccess;
using System;
using System.Data;
using System.Threading.Tasks;

namespace MiApp.Repository.Repositorio.GestorDocumental.Editor
{
    public interface ITemplateContextRulesRepository
    {
        Task<AppResponses<long?>> TryGetTemplateDefinitionIdForContextAsync(
            long contextDefinitionId,
            string defaultDbAlias,
            IDbConnection? conn = null,
            IDbTransaction? trans = null);
    }

    public sealed class TemplateContextRulesRepository : ITemplateContextRulesRepository
    {
        private readonly IDbConnectionFactory _dbConnectionFactory;

        public TemplateContextRulesRepository(IDbConnectionFactory dbConnectionFactory)
        {
            _dbConnectionFactory = dbConnectionFactory;
        }

        public async Task<AppResponses<long?>> TryGetTemplateDefinitionIdForContextAsync(
            long contextDefinitionId,
            string defaultDbAlias,
            IDbConnection? conn = null,
            IDbTransaction? trans = null)
        {
            if (string.IsNullOrWhiteSpace(defaultDbAlias))
            {
                return Validation("defaultDbAlias", "DefaultDbAlias requerido");
            }

            if (contextDefinitionId <= 0)
            {
                return Validation("contextDefinitionId", "ContextDefinitionId requerido");
            }

            bool isExternalConn = conn != null;
            IDbConnection? localConn = isExternalConn ? conn : null;

            try
            {
                if (!isExternalConn)
                {
                    localConn = await _dbConnectionFactory.GetOpenConnectionAsync(defaultDbAlias.Trim());
                }

                const string sql = @"
SELECT r.template_definition_id
FROM ra_editor_template_context_rules r
JOIN ra_editor_template_definitions d
  ON d.template_definition_id = r.template_definition_id
WHERE r.context_definition_id = @contextDefinitionId
  AND r.is_active = 1
  AND d.is_active = 1
ORDER BY r.priority_order ASC, r.template_context_rule_id ASC
LIMIT 1;";

                var id = await localConn!.ExecuteScalarAsync<long?>(sql, new { contextDefinitionId }, trans);
                return new AppResponses<long?> { success = true, message = "OK", data = id, errors = Array.Empty<object>() };
            }
            catch (Exception ex)
            {
                return new AppResponses<long?>
                {
                    success = false,
                    message = "Error consultando reglas de plantilla por contexto",
                    data = null,
                    errors = [new AppError { Type = "Exception", Field = "contextDefinitionId", Message = ex.Message }]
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

        private static AppResponses<long?> Validation(string field, string message)
        {
            return new AppResponses<long?>
            {
                success = false,
                message = message,
                data = null,
                errors = [new AppError { Type = "Validation", Field = field, Message = message }]
            };
        }
    }
}

