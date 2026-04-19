using Dapper;
using MiApp.DTOs.DTOs.Errors;
using MiApp.DTOs.DTOs.GestorDocumental.Editor;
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
    public interface ITemplateDefinitionsRepository
    {
        Task<AppResponses<TemplateDefinitionDto?>> CreateDefinitionAsync(CreateTemplateDefinitionDto request, string defaultDbAlias, IDbConnection? conn = null, IDbTransaction? trans = null);
        Task<AppResponses<TemplateVersionDto?>> CreateVersionAsync(long templateDefinitionId, CreateTemplateVersionDto request, string defaultDbAlias, IDbConnection? conn = null, IDbTransaction? trans = null);
        Task<AppResponses<TemplateDefinitionDto?>> GetDefinitionByIdAsync(long templateDefinitionId, string defaultDbAlias, IDbConnection? conn = null, IDbTransaction? trans = null);
        Task<AppResponses<TemplateDefinitionDto?>> GetDefinitionByCodeAsync(string templateCode, string defaultDbAlias, IDbConnection? conn = null, IDbTransaction? trans = null);
        Task<AppResponses<IReadOnlyCollection<TemplateVersionDto>>> GetVersionsByCodeAsync(string templateCode, string defaultDbAlias, IDbConnection? conn = null, IDbTransaction? trans = null);
        Task<AppResponses<IReadOnlyCollection<TemplateVersionDto>>> GetVersionsByDefinitionIdAsync(long templateDefinitionId, string defaultDbAlias, IDbConnection? conn = null, IDbTransaction? trans = null);
    }

    public sealed class TemplateDefinitionsRepository : ITemplateDefinitionsRepository
    {
        private readonly IDbConnectionFactory _dbConnectionFactory;

        public TemplateDefinitionsRepository(IDbConnectionFactory dbConnectionFactory)
        {
            _dbConnectionFactory = dbConnectionFactory;
        }

        public async Task<AppResponses<TemplateDefinitionDto?>> CreateDefinitionAsync(CreateTemplateDefinitionDto request, string defaultDbAlias, IDbConnection? conn = null, IDbTransaction? trans = null)
        {
            if (string.IsNullOrWhiteSpace(defaultDbAlias)) return ValidationDefinition("defaultDbAlias", "DefaultDbAlias requerido");
            if (request == null) return ValidationDefinition("request", "Request requerido");
            if (string.IsNullOrWhiteSpace(request.TemplateCode)) return ValidationDefinition("templateCode", "TemplateCode requerido");
            if (string.IsNullOrWhiteSpace(request.TemplateName)) return ValidationDefinition("templateName", "TemplateName requerido");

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

                var code = request.TemplateCode.Trim().ToUpperInvariant();
                var exists = await localConn!.ExecuteScalarAsync<long>(
                    "SELECT template_definition_id FROM ra_editor_template_definitions WHERE template_code = @code LIMIT 1;",
                    new { code },
                    localTrans);

                if (exists > 0)
                {
                    if (!isExternalConn) localTrans!.Rollback();
                    return new AppResponses<TemplateDefinitionDto?>
                    {
                        success = false,
                        message = "TemplateCode ya existe",
                        data = null,
                        errors = [new AppError { Type = "Validation", Field = "templateCode", Message = "TemplateCode ya existe" }]
                    };
                }

                var now = DateTime.UtcNow;
                const string sqlInsert = @"
INSERT INTO ra_editor_template_definitions
(
  template_code,
  template_name,
  module_name,
  description,
  is_active,
  created_by,
  created_at
)
VALUES
(
  @templateCode,
  @templateName,
  @moduleName,
  @description,
  1,
  @createdBy,
  @createdAt
);
SELECT LAST_INSERT_ID();";

                var id = await localConn.ExecuteScalarAsync<long>(sqlInsert, new
                {
                    templateCode = code,
                    templateName = request.TemplateName.Trim(),
                    moduleName = string.IsNullOrWhiteSpace(request.ModuleName) ? null : request.ModuleName.Trim(),
                    description = string.IsNullOrWhiteSpace(request.Description) ? null : request.Description.Trim(),
                    createdBy = request.CreatedBy,
                    createdAt = now
                }, localTrans);

                var fetched = await GetDefinitionByIdAsync(id, localConn, localTrans);
                if (!fetched.success)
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
                return ErrorDefinition("Error creando plantilla", ex.Message);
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

        public async Task<AppResponses<TemplateVersionDto?>> CreateVersionAsync(long templateDefinitionId, CreateTemplateVersionDto request, string defaultDbAlias, IDbConnection? conn = null, IDbTransaction? trans = null)
        {
            if (string.IsNullOrWhiteSpace(defaultDbAlias)) return ValidationVersion("defaultDbAlias", "DefaultDbAlias requerido");
            if (templateDefinitionId <= 0) return ValidationVersion("templateDefinitionId", "TemplateDefinitionId requerido");
            if (request == null) return ValidationVersion("request", "Request requerido");
            if (request.VersionNumber <= 0) return ValidationVersion("versionNumber", "VersionNumber requerido");
            if (string.IsNullOrWhiteSpace(request.TemplateHtml)) return ValidationVersion("templateHtml", "TemplateHtml requerido");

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

                var defExists = await localConn!.ExecuteScalarAsync<long>(
                    "SELECT template_definition_id FROM ra_editor_template_definitions WHERE template_definition_id = @id AND is_active = 1 LIMIT 1;",
                    new { id = templateDefinitionId },
                    localTrans);

                if (defExists <= 0)
                {
                    if (!isExternalConn) localTrans!.Rollback();
                    return new AppResponses<TemplateVersionDto?>
                    {
                        success = false,
                        message = "Plantilla no existe o está inactiva",
                        data = null,
                        errors = [new AppError { Type = "Validation", Field = "templateCode", Message = "Plantilla no existe o está inactiva" }]
                    };
                }

                var dup = await localConn.ExecuteScalarAsync<long>(
                    "SELECT template_version_id FROM ra_editor_template_versions WHERE template_definition_id = @id AND version_number = @ver LIMIT 1;",
                    new { id = templateDefinitionId, ver = request.VersionNumber },
                    localTrans);

                if (dup > 0)
                {
                    if (!isExternalConn) localTrans!.Rollback();
                    return new AppResponses<TemplateVersionDto?>
                    {
                        success = false,
                        message = "VersionNumber ya existe para esta plantilla",
                        data = null,
                        errors = [new AppError { Type = "Validation", Field = "versionNumber", Message = "VersionNumber ya existe para esta plantilla" }]
                    };
                }

                var now = DateTime.UtcNow;
                const string sqlInsert = @"
INSERT INTO ra_editor_template_versions
(
  template_definition_id,
  version_number,
  template_html,
  is_active,
  is_published,
  created_by,
  created_at
)
VALUES
(
  @templateDefinitionId,
  @versionNumber,
  @templateHtml,
  1,
  @isPublished,
  @createdBy,
  @createdAt
);
SELECT LAST_INSERT_ID();";

                var newId = await localConn.ExecuteScalarAsync<long>(sqlInsert, new
                {
                    templateDefinitionId,
                    versionNumber = request.VersionNumber,
                    templateHtml = request.TemplateHtml,
                    isPublished = request.IsPublished ? 1 : 0,
                    createdBy = request.CreatedBy,
                    createdAt = now
                }, localTrans);

                var fetched = await GetVersionByIdAsync(newId, localConn, localTrans);
                if (!fetched.success)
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
                return ErrorVersion("Error creando versión", ex.Message);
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

        public async Task<AppResponses<TemplateDefinitionDto?>> GetDefinitionByCodeAsync(string templateCode, string defaultDbAlias, IDbConnection? conn = null, IDbTransaction? trans = null)
        {
            if (string.IsNullOrWhiteSpace(defaultDbAlias)) return ValidationDefinition("defaultDbAlias", "DefaultDbAlias requerido");
            if (string.IsNullOrWhiteSpace(templateCode)) return ValidationDefinition("templateCode", "TemplateCode requerido");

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
  template_definition_id AS TemplateDefinitionId,
  template_code AS TemplateCode,
  template_name AS TemplateName,
  module_name AS ModuleName,
  description AS Description,
  is_active AS IsActive,
  created_by AS CreatedBy,
  created_at AS CreatedAt
FROM ra_editor_template_definitions
WHERE template_code = @code
LIMIT 1;";

                var def = await localConn!.QueryFirstOrDefaultAsync<TemplateDefinitionDto>(sql, new { code = templateCode.Trim().ToUpperInvariant() }, trans);

                if (def == null)
                {
                    return new AppResponses<TemplateDefinitionDto?> { success = true, message = "Sin resultados", data = null, errors = Array.Empty<object>() };
                }

                return new AppResponses<TemplateDefinitionDto?> { success = true, message = "OK", data = def, errors = Array.Empty<object>() };
            }
            catch (Exception ex)
            {
                return ErrorDefinition("Error consultando plantilla", ex.Message);
            }
            finally
            {
                if (!isExternalConn)
                {
                    localConn?.Dispose();
                }
            }
        }

        public async Task<AppResponses<TemplateDefinitionDto?>> GetDefinitionByIdAsync(long templateDefinitionId, string defaultDbAlias, IDbConnection? conn = null, IDbTransaction? trans = null)
        {
            if (string.IsNullOrWhiteSpace(defaultDbAlias)) return ValidationDefinition("defaultDbAlias", "DefaultDbAlias requerido");
            if (templateDefinitionId <= 0) return ValidationDefinition("templateDefinitionId", "TemplateDefinitionId requerido");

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
  template_definition_id AS TemplateDefinitionId,
  template_code AS TemplateCode,
  template_name AS TemplateName,
  module_name AS ModuleName,
  description AS Description,
  is_active AS IsActive,
  created_by AS CreatedBy,
  created_at AS CreatedAt
FROM ra_editor_template_definitions
WHERE template_definition_id = @id
LIMIT 1;";

                var def = await localConn!.QueryFirstOrDefaultAsync<TemplateDefinitionDto>(sql, new { id = templateDefinitionId }, trans);
                return new AppResponses<TemplateDefinitionDto?> { success = true, message = def == null ? "Sin resultados" : "OK", data = def, errors = Array.Empty<object>() };
            }
            catch (Exception ex)
            {
                return ErrorDefinition("Error consultando plantilla", ex.Message);
            }
            finally
            {
                if (!isExternalConn)
                {
                    localConn?.Dispose();
                }
            }
        }

        public async Task<AppResponses<IReadOnlyCollection<TemplateVersionDto>>> GetVersionsByCodeAsync(string templateCode, string defaultDbAlias, IDbConnection? conn = null, IDbTransaction? trans = null)
        {
            if (string.IsNullOrWhiteSpace(defaultDbAlias)) return new AppResponses<IReadOnlyCollection<TemplateVersionDto>> { success = false, message = "DefaultDbAlias requerido", data = Array.Empty<TemplateVersionDto>(), errors = [new AppError { Type = "Validation", Field = "defaultDbAlias", Message = "DefaultDbAlias requerido" }] };
            if (string.IsNullOrWhiteSpace(templateCode)) return new AppResponses<IReadOnlyCollection<TemplateVersionDto>> { success = false, message = "TemplateCode requerido", data = Array.Empty<TemplateVersionDto>(), errors = [new AppError { Type = "Validation", Field = "templateCode", Message = "TemplateCode requerido" }] };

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
  v.template_version_id AS TemplateVersionId,
  v.template_definition_id AS TemplateDefinitionId,
  v.version_number AS VersionNumber,
  v.template_html AS TemplateHtml,
  v.is_active AS IsActive,
  v.is_published AS IsPublished,
  v.created_by AS CreatedBy,
  v.created_at AS CreatedAt
FROM ra_editor_template_versions v
JOIN ra_editor_template_definitions d ON d.template_definition_id = v.template_definition_id
WHERE d.template_code = @code
ORDER BY v.version_number DESC, v.template_version_id DESC;";

                var rows = (await localConn!.QueryAsync<TemplateVersionDto>(sql, new { code = templateCode.Trim().ToUpperInvariant() }, trans)).ToList();
                return new AppResponses<IReadOnlyCollection<TemplateVersionDto>> { success = true, message = "OK", data = rows, errors = Array.Empty<object>() };
            }
            catch (Exception ex)
            {
                return new AppResponses<IReadOnlyCollection<TemplateVersionDto>>
                {
                    success = false,
                    message = "Error consultando versiones: " + ex.Message,
                    data = Array.Empty<TemplateVersionDto>(),
                    errors = [new AppError { Type = "Exception", Field = "templateCode", Message = ex.Message }]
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

        public async Task<AppResponses<IReadOnlyCollection<TemplateVersionDto>>> GetVersionsByDefinitionIdAsync(long templateDefinitionId, string defaultDbAlias, IDbConnection? conn = null, IDbTransaction? trans = null)
        {
            if (string.IsNullOrWhiteSpace(defaultDbAlias)) return new AppResponses<IReadOnlyCollection<TemplateVersionDto>> { success = false, message = "DefaultDbAlias requerido", data = Array.Empty<TemplateVersionDto>(), errors = [new AppError { Type = "Validation", Field = "defaultDbAlias", Message = "DefaultDbAlias requerido" }] };
            if (templateDefinitionId <= 0) return new AppResponses<IReadOnlyCollection<TemplateVersionDto>> { success = false, message = "TemplateDefinitionId requerido", data = Array.Empty<TemplateVersionDto>(), errors = [new AppError { Type = "Validation", Field = "templateDefinitionId", Message = "TemplateDefinitionId requerido" }] };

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
  template_version_id AS TemplateVersionId,
  template_definition_id AS TemplateDefinitionId,
  version_number AS VersionNumber,
  template_html AS TemplateHtml,
  is_active AS IsActive,
  is_published AS IsPublished,
  created_by AS CreatedBy,
  created_at AS CreatedAt
FROM ra_editor_template_versions
WHERE template_definition_id = @templateDefinitionId
ORDER BY version_number DESC, template_version_id DESC;";

                var rows = (await localConn!.QueryAsync<TemplateVersionDto>(sql, new { templateDefinitionId }, trans)).ToList();
                return new AppResponses<IReadOnlyCollection<TemplateVersionDto>> { success = true, message = "OK", data = rows, errors = Array.Empty<object>() };
            }
            catch (Exception ex)
            {
                return new AppResponses<IReadOnlyCollection<TemplateVersionDto>>
                {
                    success = false,
                    message = "Error consultando versiones: " + ex.Message,
                    data = Array.Empty<TemplateVersionDto>(),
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

        private static async Task<AppResponses<TemplateDefinitionDto?>> GetDefinitionByIdAsync(long id, IDbConnection conn, IDbTransaction trans)
        {
            const string sql = @"
SELECT
  template_definition_id AS TemplateDefinitionId,
  template_code AS TemplateCode,
  template_name AS TemplateName,
  module_name AS ModuleName,
  description AS Description,
  is_active AS IsActive,
  created_by AS CreatedBy,
  created_at AS CreatedAt
FROM ra_editor_template_definitions
WHERE template_definition_id = @id
LIMIT 1;";

            var def = await conn.QueryFirstOrDefaultAsync<TemplateDefinitionDto>(sql, new { id }, trans);
            if (def == null) return ErrorDefinition("Plantilla no encontrada", "ID: " + id);
            return new AppResponses<TemplateDefinitionDto?> { success = true, message = "YES", data = def, errors = Array.Empty<object>() };
        }

        private static async Task<AppResponses<TemplateVersionDto?>> GetVersionByIdAsync(long id, IDbConnection conn, IDbTransaction trans)
        {
            const string sql = @"
SELECT
  template_version_id AS TemplateVersionId,
  template_definition_id AS TemplateDefinitionId,
  version_number AS VersionNumber,
  template_html AS TemplateHtml,
  is_active AS IsActive,
  is_published AS IsPublished,
  created_by AS CreatedBy,
  created_at AS CreatedAt
FROM ra_editor_template_versions
WHERE template_version_id = @id
LIMIT 1;";

            var ver = await conn.QueryFirstOrDefaultAsync<TemplateVersionDto>(sql, new { id }, trans);
            if (ver == null) return ErrorVersion("Versión no encontrada", "ID: " + id);
            return new AppResponses<TemplateVersionDto?> { success = true, message = "YES", data = ver, errors = Array.Empty<object>() };
        }

        private static AppResponses<TemplateDefinitionDto?> ValidationDefinition(string field, string message)
            => new AppResponses<TemplateDefinitionDto?> { success = false, message = message, data = null, errors = [new AppError { Type = "Validation", Field = field, Message = message }] };

        private static AppResponses<TemplateDefinitionDto?> ErrorDefinition(string message, string detail)
            => new AppResponses<TemplateDefinitionDto?> { success = false, message = message, data = null, errors = [new AppError { Type = "Error", Field = "System", Message = detail }] };

        private static AppResponses<TemplateVersionDto?> ValidationVersion(string field, string message)
            => new AppResponses<TemplateVersionDto?> { success = false, message = message, data = null, errors = [new AppError { Type = "Validation", Field = field, Message = message }] };

        private static AppResponses<TemplateVersionDto?> ErrorVersion(string message, string detail)
            => new AppResponses<TemplateVersionDto?> { success = false, message = message, data = null, errors = [new AppError { Type = "Error", Field = "System", Message = detail }] };
    }
}
