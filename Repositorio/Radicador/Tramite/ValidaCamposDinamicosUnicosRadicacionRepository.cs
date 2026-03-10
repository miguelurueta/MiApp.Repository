using Dapper;
using MiApp.DTOs.DTOs.Errors;
using MiApp.DTOs.DTOs.Utilidades;
using MiApp.Repository.Repositorio.DataAccess;
using System.Text.RegularExpressions;

namespace MiApp.Repository.Repositorio.Radicador.Tramite
{
    public interface IValidaCamposDinamicosUnicosRadicacionRepository
    {
        /// <summary>
        /// Consulta coincidencias de valores en campos dinamicos marcados como unicos.
        /// </summary>
        /// <param name="idPlantilla">Identificador de plantilla.</param>
        /// <param name="defaultDbAlias">Alias de base de datos.</param>
        /// <param name="valoresCampo">Mapa campo->valor a validar.</param>
        /// <returns>Coincidencias campo->cantidad envueltas en AppResponses.</returns>
        Task<AppResponses<Dictionary<string, int>?>> SolicitaCoincidenciasCamposUnicosAsync(
            int idPlantilla,
            string defaultDbAlias,
            IReadOnlyDictionary<string, string> valoresCampo);
    }

    public sealed class ValidaCamposDinamicosUnicosRadicacionRepository : IValidaCamposDinamicosUnicosRadicacionRepository
    {
        private readonly IDbConnectionFactory _dbConnectionFactory;

        public ValidaCamposDinamicosUnicosRadicacionRepository(IDbConnectionFactory dbConnectionFactory)
        {
            _dbConnectionFactory = dbConnectionFactory;
        }

        /// <summary>
        /// Ejecuta validaciones de unicidad por campo sobre la tabla de plantilla.
        /// </summary>
        /// <param name="idPlantilla">Identificador de plantilla.</param>
        /// <param name="defaultDbAlias">Alias de base de datos.</param>
        /// <param name="valoresCampo">Valores de campos dinamicos unicos.</param>
        /// <returns>AppResponses con campos duplicados detectados.</returns>
        public async Task<AppResponses<Dictionary<string, int>?>> SolicitaCoincidenciasCamposUnicosAsync(
            int idPlantilla,
            string defaultDbAlias,
            IReadOnlyDictionary<string, string> valoresCampo)
        {
            if (string.IsNullOrWhiteSpace(defaultDbAlias))
            {
                return Validation("defaultDbAlias", "DefaultDbAlias requerido");
            }

            if (idPlantilla <= 0)
            {
                return Validation("IdPlantilla", "IdPlantilla requerido");
            }

            if (valoresCampo == null || valoresCampo.Count == 0)
            {
                return NoResults();
            }

            try
            {
                using var conn = await _dbConnectionFactory.GetOpenConnectionAsync(defaultDbAlias);

                const string sqlTabla = """
                    SELECT Nombre_Plantilla_Radicado
                    FROM system_plantilla_radicado
                    WHERE id_Plantilla = @idPlantilla
                    LIMIT 1;
                    """;

                var tablaPlantilla = await conn.QuerySingleOrDefaultAsync<string>(sqlTabla, new { idPlantilla });
                if (string.IsNullOrWhiteSpace(tablaPlantilla))
                {
                    return NoResults();
                }

                tablaPlantilla = tablaPlantilla.Trim();
                if (!Regex.IsMatch(tablaPlantilla, "^[A-Za-z0-9_]+$"))
                {
                    return Validation("Nombre_Plantilla_Radicado", "Nombre de tabla de plantilla invalido");
                }

                const string sqlColumnas = """
                    SELECT COLUMN_NAME
                    FROM information_schema.columns
                    WHERE table_schema = DATABASE()
                      AND table_name = @tableName;
                    """;

                var columnasTabla = (await conn.QueryAsync<string>(sqlColumnas, new { tableName = tablaPlantilla }))
                    .Where(c => !string.IsNullOrWhiteSpace(c))
                    .ToHashSet(StringComparer.OrdinalIgnoreCase);

                if (columnasTabla.Count == 0)
                {
                    return NoResults();
                }

                var coincidencias = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase);
                foreach (var campo in valoresCampo)
                {
                    var nombreCampo = campo.Key?.Trim() ?? string.Empty;
                    var valor = campo.Value?.Trim() ?? string.Empty;
                    if (string.IsNullOrWhiteSpace(nombreCampo) || string.IsNullOrWhiteSpace(valor))
                    {
                        continue;
                    }

                    if (!Regex.IsMatch(nombreCampo, "^[A-Za-z0-9_]+$"))
                    {
                        continue;
                    }

                    if (!columnasTabla.Contains(nombreCampo))
                    {
                        continue;
                    }

                    var sql = $"""
                        SELECT COUNT(1)
                        FROM {tablaPlantilla}
                        WHERE {nombreCampo} = @valor;
                        """;

                    var total = await conn.ExecuteScalarAsync<int>(sql, new { valor });
                    if (total > 0)
                    {
                        coincidencias[nombreCampo] = total;
                    }
                }

                if (coincidencias.Count == 0)
                {
                    return NoResults();
                }

                return new AppResponses<Dictionary<string, int>?>
                {
                    success = true,
                    message = "OK",
                    errors = [],
                    data = coincidencias
                };
            }
            catch (Exception ex)
            {
                return new AppResponses<Dictionary<string, int>?>
                {
                    success = false,
                    message = "Error consultando campos unicos dinamicos",
                    errors =
                    [
                        new AppError
                        {
                            Field = "IdTipoTramite",
                            Message = ex.Message,
                            Type = "Exception"
                        }
                    ],
                    data = []
                };
            }
        }

        private static AppResponses<Dictionary<string, int>?> NoResults()
        {
            return new AppResponses<Dictionary<string, int>?>
            {
                success = true,
                message = "Sin resultados",
                errors = [],
                data = null
            };
        }

        private static AppResponses<Dictionary<string, int>?> Validation(string field, string message)
        {
            return new AppResponses<Dictionary<string, int>?>
            {
                success = false,
                message = message,
                errors =
                [
                    new AppError
                    {
                        Field = field,
                        Message = message,
                        Type = "Validation"
                    }
                ],
                data = []
            };
        }
    }
}
