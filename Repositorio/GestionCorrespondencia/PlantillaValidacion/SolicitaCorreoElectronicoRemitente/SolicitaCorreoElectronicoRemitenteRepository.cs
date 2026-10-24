using System;
using System.Diagnostics;
using System.Text.RegularExpressions;
using Dapper;
using MiApp.DTOs.DTOs.Errors;
using MiApp.DTOs.DTOs.Utilidades;
using MiApp.Repository.Repositorio.DataAccess;
using Microsoft.Extensions.Logging;

namespace MiApp.Repository.Repositorio.GestionCorrespondencia.PlantillaValidacion.SolicitaCorreoElectronicoRemitente
{
    public interface ISolicitaCorreoElectronicoRemitenteRepository
    {
        Task<AppResponses<string>> SolicitaCorreoElectronicoRemitenteAsync(
            long idPlantillaRadicado,
            long idDestinatarioExterno,
            string defaultDbAlias);
        Task<AppResponses<string>> SolicitaCorreoElectronicoRemitenteAsync(long idPlantillaRadicado,
            long idDestinatarioExterno, string defaultDbAlias, DatabaseOperationDiagnostics diagnostic);
    }

    public sealed class SolicitaCorreoElectronicoRemitenteRepository : ISolicitaCorreoElectronicoRemitenteRepository
    {
        private static readonly Regex IdentifierRegex = new(@"^[A-Za-z0-9_]+$", RegexOptions.Compiled);

        private readonly IDbConnectionFactory _dbConnectionFactory;
        private readonly ILogger<SolicitaCorreoElectronicoRemitenteRepository> _logger;

        public SolicitaCorreoElectronicoRemitenteRepository(
            IDbConnectionFactory dbConnectionFactory,
            ILogger<SolicitaCorreoElectronicoRemitenteRepository> logger)
        {
            _dbConnectionFactory = dbConnectionFactory;
            _logger = logger;
        }

        public async Task<AppResponses<string>> SolicitaCorreoElectronicoRemitenteAsync(
            long idPlantillaRadicado,
            long idDestinatarioExterno,
            string defaultDbAlias)
            => await Read(idPlantillaRadicado, idDestinatarioExterno, defaultDbAlias, null);

        public Task<AppResponses<string>> SolicitaCorreoElectronicoRemitenteAsync(long idPlantillaRadicado,
            long idDestinatarioExterno, string defaultDbAlias, DatabaseOperationDiagnostics diagnostic)
            => Read(idPlantillaRadicado, idDestinatarioExterno, defaultDbAlias, diagnostic);

        private async Task<AppResponses<string>> Read(long idPlantillaRadicado, long idDestinatarioExterno,
            string defaultDbAlias, DatabaseOperationDiagnostics? diagnostic)
        {
            try
            {
                if (string.IsNullOrWhiteSpace(defaultDbAlias))
                {
                    return Validation("defaultDbAlias", "DefaultDbAlias requerido");
                }

                if (idPlantillaRadicado <= 0)
                {
                    return Validation("idPlantillaRadicado", "IdPlantillaRadicado requerido");
                }

                if (idDestinatarioExterno <= 0)
                {
                    return Validation("idDestinatarioExterno", "IdDestinatarioExterno requerido");
                }

                using var conn = await _dbConnectionFactory.GetOpenConnectionAsync(defaultDbAlias.Trim());
                var sw = Stopwatch.StartNew();
                var dbName = await conn.ExecuteScalarAsync<string>("SELECT DATABASE()");

                // 1) Script asociado a plantilla de radicado
                const string sqlScript = @"
SELECT
    Id_Script
FROM ra_script_actividades
WHERE system_plantilla_radicado_id_Plantilla = @idPlantillaRadicado
  AND Estado_Script = 1
ORDER BY Id_Script ASC
LIMIT 1;
";
                var idScript = await conn.ExecuteScalarAsync<long?>(sqlScript, new { idPlantillaRadicado });
                if (!idScript.HasValue || idScript.Value <= 0)
                {
                    return Empty("Sin resultados", diagnostic is not null);
                }

                // 2) Plantilla de validación relacionada a ese script
                const string sqlPlantillaValidacionId = @"
SELECT
    Plantilla_Validacion_Id_Plantilla_Validacion
FROM relacion_script_plantilla
WHERE script_actividades_id_script = @idScript
LIMIT 1;
";
                var idPlantillaValidacion = await conn.ExecuteScalarAsync<int?>(sqlPlantillaValidacionId, new { idScript });
                if (!idPlantillaValidacion.HasValue || idPlantillaValidacion.Value <= 0)
                {
                    return Empty("Sin resultados", diagnostic is not null);
                }

                // 3) Campo marcado como correo electrónico
                const string sqlEmailColumn = @"
SELECT
    Nombre_Campo
FROM campos_plantilla_validacion
WHERE Plantilla_Validacion_Id_Plantilla_Validacion = @idPlantillaValidacion
  AND Campo_correo_electrnico_pqr = 1
ORDER BY Orden_Campos ASC
LIMIT 1;
";
                var emailColumn = await conn.ExecuteScalarAsync<string?>(sqlEmailColumn, new { idPlantillaValidacion });
                if (string.IsNullOrWhiteSpace(emailColumn))
                {
                    return Empty("Sin resultados", diagnostic is not null);
                }

                // 4) Nombre físico de plantilla/tabla destino
                const string sqlPlantillaNombre = @"
SELECT
    Nombre_Plantilla
FROM plantilla_validacion
WHERE Id_Plantilla_Validacion = @idPlantillaValidacion
LIMIT 1;
";
                var tableName = await conn.ExecuteScalarAsync<string?>(sqlPlantillaNombre, new { idPlantillaValidacion });
                if (string.IsNullOrWhiteSpace(tableName))
                {
                    return Empty("Sin resultados", diagnostic is not null);
                }

                // 5) Primary key de la plantilla (para poder buscar por idDestinatarioExterno)
                const string sqlPkColumn = @"
SELECT
    Nombre_Campo
FROM campos_plantilla_validacion
WHERE plantilla_validacion_id_plantilla_validacion = @idPlantillaValidacion
  AND Campo_Primari_key = 1
LIMIT 1;
";
                var pkColumn = await conn.ExecuteScalarAsync<string?>(sqlPkColumn, new { idPlantillaValidacion });
                if (string.IsNullOrWhiteSpace(pkColumn))
                {
                    return Empty("Sin resultados", diagnostic is not null);
                }

                emailColumn = emailColumn.Trim();
                tableName = tableName.Trim();
                pkColumn = pkColumn.Trim();

                if (!IsSafeIdentifier(tableName) || !IsSafeIdentifier(emailColumn) || !IsSafeIdentifier(pkColumn))
                {
                    return Validation("dynamicQuery", "Identificadores inválidos para consulta dinámica");
                }

                // 6) Validar existencia en INFORMATION_SCHEMA antes de ejecutar SQL dinámico
                const string sqlValidateTable = @"
SELECT COUNT(*)
FROM INFORMATION_SCHEMA.TABLES
WHERE TABLE_SCHEMA = DATABASE()
  AND TABLE_NAME = @tableName;
";
                var tableExists = await conn.ExecuteScalarAsync<long>(sqlValidateTable, new { tableName });
                if (tableExists <= 0)
                {
                    return Empty("Sin resultados", diagnostic is not null);
                }

                const string sqlValidateColumn = @"
SELECT COUNT(*)
FROM INFORMATION_SCHEMA.COLUMNS
WHERE TABLE_SCHEMA = DATABASE()
  AND TABLE_NAME = @tableName
  AND COLUMN_NAME = @columnName;
";
                var emailColumnExists = await conn.ExecuteScalarAsync<long>(sqlValidateColumn, new { tableName, columnName = emailColumn });
                var pkColumnExists = await conn.ExecuteScalarAsync<long>(sqlValidateColumn, new { tableName, columnName = pkColumn });
                if (emailColumnExists <= 0 || pkColumnExists <= 0)
                {
                    return Empty("Sin resultados", diagnostic is not null);
                }

                // 7) Obtener valor real del campo
                var sqlValue = $@"
SELECT `{emailColumn}` AS Email
FROM `{tableName}`
WHERE `{pkColumn}` = @idDestinatarioExterno
LIMIT 1;
";
                var email = await conn.ExecuteScalarAsync<string?>(sqlValue, new { idDestinatarioExterno });
                sw.Stop();

                if (diagnostic is null) _logger.LogInformation(
                    "SolicitaCorreoElectronicoRemitente: idPlantillaRadicado={IdPlantillaRadicado} idDestinatarioExterno={IdDestinatarioExterno} alias={Alias} db={Db} script={Script} plantillaValidacion={PlantillaValidacion} table={Table} emailCol={EmailCol} pkCol={PkCol} ms={Ms}",
                    idPlantillaRadicado,
                    idDestinatarioExterno,
                    defaultDbAlias.Trim(),
                    dbName,
                    idScript.Value,
                    idPlantillaValidacion.Value,
                    tableName,
                    emailColumn,
                    pkColumn,
                    sw.ElapsedMilliseconds
                );

                if (string.IsNullOrWhiteSpace(email))
                {
                    return Empty("Sin resultados");
                }

                return new AppResponses<string>
                {
                    success = true,
                    message = "YES",
                    data = email,
                    meta = new AppMeta { Status = "success" },
                    errors = []
                };
            }
            catch (Exception ex)
            {
                diagnostic?.Capture("read-primary-email", ex);
                return new AppResponses<string>
                {
                    success = false,
                    message = "Error consultando correo electrónico remitente",
                    data = string.Empty,
                    meta = new AppMeta { Status = "error" },
                    errors =
                    [
                        new AppError
                        {
                            Type = "Exception",
                            Field = "defaultDbAlias",
                            Message = ex.Message
                        }
                    ]
                };
            }
        }

        private static bool IsSafeIdentifier(string identifier)
            => !string.IsNullOrWhiteSpace(identifier) && IdentifierRegex.IsMatch(identifier);

        private static AppResponses<string> Empty(string message, bool configurationMissing = false)
        {
            return new AppResponses<string>
            {
                success = true,
                message = message,
                data = string.Empty,
                meta = new AppMeta { Status = configurationMissing ? "configuration_missing" : "empty" },
                errors = []
            };
        }

        private static AppResponses<string> Validation(string field, string message)
        {
            return new AppResponses<string>
            {
                success = false,
                message = message,
                data = string.Empty,
                meta = new AppMeta { Status = "error" },
                errors =
                [
                    new AppError
                    {
                        Type = "Validation",
                        Field = field,
                        Message = message
                    }
                ]
            };
        }
    }
}
