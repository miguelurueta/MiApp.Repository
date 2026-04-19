using Dapper;
using MiApp.DTOs.DTOs.Errors;
using MiApp.DTOs.DTOs.GestorDocumental.Editor;
using MiApp.DTOs.DTOs.Utilidades;
using MiApp.Repository.Repositorio.DataAccess;
using System;
using System.Collections.Generic;
using System.Data;
using System.Linq;
using System.Threading.Tasks;

namespace MiApp.Repository.Repositorio.GestorDocumental.Editor
{
    public interface ITemplateTokensRepository
    {
        Task<AppResponses<IReadOnlyCollection<TemplateTokenDto>>> GetTokensByDefinitionIdAsync(
            long templateDefinitionId,
            string defaultDbAlias,
            IDbConnection? conn = null,
            IDbTransaction? trans = null);
    }

    public sealed class TemplateTokensRepository : ITemplateTokensRepository
    {
        private readonly IDbConnectionFactory _dbConnectionFactory;

        public TemplateTokensRepository(IDbConnectionFactory dbConnectionFactory)
        {
            _dbConnectionFactory = dbConnectionFactory;
        }

        public async Task<AppResponses<IReadOnlyCollection<TemplateTokenDto>>> GetTokensByDefinitionIdAsync(
            long templateDefinitionId,
            string defaultDbAlias,
            IDbConnection? conn = null,
            IDbTransaction? trans = null)
        {
            if (string.IsNullOrWhiteSpace(defaultDbAlias))
            {
                return Validation("defaultDbAlias", "DefaultDbAlias requerido");
            }

            if (templateDefinitionId <= 0)
            {
                return Validation("templateDefinitionId", "TemplateDefinitionId requerido");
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
SELECT
  template_token_id AS TemplateTokenId,
  template_definition_id AS TemplateDefinitionId,
  token_code AS TokenCode,
  token_label AS TokenLabel,
  source_type AS SourceType,
  source_key AS SourceKey,
  is_required AS IsRequired,
  is_editable AS IsEditable,
  default_value AS DefaultValue,
  created_by AS CreatedBy,
  created_at AS CreatedAt
FROM ra_editor_template_tokens
WHERE template_definition_id = @templateDefinitionId
ORDER BY template_token_id;";

                var items = (await localConn!.QueryAsync<TemplateTokenDto>(sql, new { templateDefinitionId }, trans)).ToList();
                return new AppResponses<IReadOnlyCollection<TemplateTokenDto>>
                {
                    success = true,
                    message = "OK",
                    data = items,
                    errors = Array.Empty<object>()
                };
            }
            catch (Exception ex)
            {
                return new AppResponses<IReadOnlyCollection<TemplateTokenDto>>
                {
                    success = false,
                    message = "Error consultando tokens de plantilla",
                    data = Array.Empty<TemplateTokenDto>(),
                    errors = [new AppError { Type = "Exception", Field = "templateDefinitionId", Message = ex.Message }]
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

        private static AppResponses<IReadOnlyCollection<TemplateTokenDto>> Validation(string field, string message)
        {
            return new AppResponses<IReadOnlyCollection<TemplateTokenDto>>
            {
                success = false,
                message = message,
                data = Array.Empty<TemplateTokenDto>(),
                errors = [new AppError { Type = "Validation", Field = field, Message = message }]
            };
        }
    }
}

