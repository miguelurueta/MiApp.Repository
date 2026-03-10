using Dapper;
using MiApp.DTOs.DTOs.Errors;
using MiApp.DTOs.DTOs.Utilidades;
using MiApp.Models.Models.Radicacion.PlantillaRadicado;
using MiApp.Repository.Repositorio.DataAccess;
using System.Text.RegularExpressions;

namespace MiApp.Repository.Repositorio.Radicador.Tramite
{
    public interface IValidaTipoCamposRepository
    {
        /// <summary>
        /// Consulta tipos de campos de la tabla de plantilla para validación de compatibilidad.
        /// </summary>
        /// <param name="idPlantilla">Identificador de la plantilla.</param>
        /// <param name="defaultDbAlias">Alias de base de datos.</param>
        /// <param name="detallePlantilla">Estructura dinámica de plantilla.</param>
        /// <returns>Mapa campo - tipo de dato envuelto en AppResponses.</returns>
        Task<AppResponses<Dictionary<string, string>?>> SolicitaTiposCamposAsync(
            int idPlantilla,
            string defaultDbAlias,
            IReadOnlyCollection<DetallePlantillaRadicado> detallePlantilla);
    }

    public sealed class ValidaTipoCamposRepository : IValidaTipoCamposRepository
    {
        private readonly IDbConnectionFactory _dbConnectionFactory;

        public ValidaTipoCamposRepository(IDbConnectionFactory dbConnectionFactory)
        {
            _dbConnectionFactory = dbConnectionFactory;
        }

        /// <summary>
        /// Recupera tipos de campo desde information_schema.columns y detalle_plantilla_radicado.
        /// </summary>
        /// <param name="idPlantilla">Identificador de la plantilla.</param>
        /// <param name="defaultDbAlias">Alias de base de datos.</param>
        /// <param name="detallePlantilla">Estructura dinámica de plantilla.</param>
        /// <returns>Mapa campo - tipo para validación de compatibilidad de datos.</returns>
        public async Task<AppResponses<Dictionary<string, string>?>> SolicitaTiposCamposAsync(
            int idPlantilla,
            string defaultDbAlias,
            IReadOnlyCollection<DetallePlantillaRadicado> detallePlantilla)
        {
            if (string.IsNullOrWhiteSpace(defaultDbAlias))
            {
                return new AppResponses<Dictionary<string, string>?>
                {
                    success = false,
                    message = "DefaultDbAlias requerido",
                    errors =
                    [
                        new AppError
                        {
                            Field = "defaultDbAlias",
                            Message = "DefaultDbAlias requerido",
                            Type = "Validation"
                        }
                    ],
                    data = []
                };
            }

            if (idPlantilla <= 0)
            {
                return new AppResponses<Dictionary<string, string>?>
                {
                    success = false,
                    message = "IdPlantilla requerido",
                    errors =
                    [
                        new AppError
                        {
                            Field = "IdPlantilla",
                            Message = "IdPlantilla requerido",
                            Type = "Validation"
                        }
                    ],
                    data = []
                };
            }

            try
            {
                using var conn = await _dbConnectionFactory.GetOpenConnectionAsync(defaultDbAlias);

                const string sqlTablaPlantilla = """
                    SELECT Nombre_Plantilla_Radicado
                    FROM system_plantilla_radicado
                    WHERE id_Plantilla = @idPlantilla
                    LIMIT 1;
                    """;

                var tablaPlantilla = await conn.QuerySingleOrDefaultAsync<string>(sqlTablaPlantilla, new { idPlantilla });
                if (string.IsNullOrWhiteSpace(tablaPlantilla))
                {
                    return new AppResponses<Dictionary<string, string>?>
                    {
                        success = true,
                        message = "Sin resultados",
                        errors = [],
                        data = null
                    };
                }

                tablaPlantilla = tablaPlantilla.Trim();
                if (!Regex.IsMatch(tablaPlantilla, "^[A-Za-z0-9_]+$"))
                {
                    return new AppResponses<Dictionary<string, string>?>
                    {
                        success = false,
                        message = "Nombre de tabla de plantilla invalido",
                        errors =
                        [
                            new AppError
                            {
                                Field = "Nombre_Plantilla_Radicado",
                                Message = tablaPlantilla,
                                Type = "Validation"
                            }
                        ],
                        data = []
                    };
                }

                const string sqlColumnas = """
                    SELECT
                        COLUMN_NAME AS ColumnName,
                        DATA_TYPE AS DataType
                    FROM information_schema.columns
                    WHERE table_schema = DATABASE()
                      AND table_name = @tableName;
                    """;

                var columnas = (await conn.QueryAsync<ColumnTypeRow>(sqlColumnas, new { tableName = tablaPlantilla })).ToList();
                var tipos = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);

                foreach (var column in columnas)
                {
                    if (column == null || string.IsNullOrWhiteSpace(column.ColumnName) || string.IsNullOrWhiteSpace(column.DataType))
                    {
                        continue;
                    }

                    tipos[column.ColumnName.Trim()] = column.DataType.Trim();
                }

                foreach (var campoDinamico in detallePlantilla ?? [])
                {
                    if (campoDinamico == null || string.IsNullOrWhiteSpace(campoDinamico.Campo_Plantilla) || string.IsNullOrWhiteSpace(campoDinamico.Tipo_Campo))
                    {
                        continue;
                    }

                    var campo = campoDinamico.Campo_Plantilla.Trim();
                    if (!tipos.ContainsKey(campo))
                    {
                        tipos[campo] = campoDinamico.Tipo_Campo.Trim();
                    }
                }

                if (tipos.Count == 0)
                {
                    return new AppResponses<Dictionary<string, string>?>
                    {
                        success = true,
                        message = "Sin resultados",
                        errors = [],
                        data = null
                    };
                }

                return new AppResponses<Dictionary<string, string>?>
                {
                    success = true,
                    message = "OK",
                    errors = [],
                    data = tipos
                };
            }
            catch (Exception ex)
            {
                return new AppResponses<Dictionary<string, string>?>
                {
                    success = false,
                    message = "Error consultando tipo de campos",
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

        private sealed class ColumnTypeRow
        {
            public string ColumnName { get; set; } = string.Empty;
            public string DataType { get; set; } = string.Empty;
        }
    }
}
