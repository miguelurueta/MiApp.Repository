using Dapper;
using MiApp.DTOs.DTOs.Errors;
using MiApp.DTOs.DTOs.Utilidades;
using MiApp.Models.Models.Radicacion.PlantillaRadicado;
using MiApp.Repository.Repositorio.DataAccess;
using System.Text.RegularExpressions;

namespace MiApp.Repository.Repositorio.Radicador.Tramite
{
    public interface IValidaDimensionCamposRepository
    {
        /// <summary>
        /// Consulta los tamanos maximos de campos de la plantilla para validar dimensiones.
        /// </summary>
        /// <param name="idPlantilla">Identificador de la plantilla.</param>
        /// <param name="defaultDbAlias">Alias de base de datos.</param>
        /// <param name="detallePlantilla">Campos dinamicos con tam_campo.</param>
        /// <returns>Mapa campo -> longitud maxima envuelto en AppResponses.</returns>
        Task<AppResponses<Dictionary<string, int>?>> SolicitaLongitudesCamposAsync(
            int idPlantilla,
            string defaultDbAlias,
            IReadOnlyCollection<DetallePlantillaRadicado> detallePlantilla);
    }

    public sealed class ValidaDimensionCamposRepository : IValidaDimensionCamposRepository
    {
        private readonly IDbConnectionFactory _dbConnectionFactory;

        public ValidaDimensionCamposRepository(IDbConnectionFactory dbConnectionFactory)
        {
            _dbConnectionFactory = dbConnectionFactory;
        }

        /// <summary>
        /// Recupera longitudes maximas desde information_schema y detalle_plantilla_radicado.
        /// </summary>
        /// <param name="idPlantilla">Identificador de la plantilla.</param>
        /// <param name="defaultDbAlias">Alias de base de datos.</param>
        /// <param name="detallePlantilla">Estructura de campos dinamicos.</param>
        /// <returns>Mapa campo-longitud para validar dimensiones.</returns>
        public async Task<AppResponses<Dictionary<string, int>?>> SolicitaLongitudesCamposAsync(
            int idPlantilla,
            string defaultDbAlias,
            IReadOnlyCollection<DetallePlantillaRadicado> detallePlantilla)
        {
            if (string.IsNullOrWhiteSpace(defaultDbAlias))
            {
                return new AppResponses<Dictionary<string, int>?>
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
                return new AppResponses<Dictionary<string, int>?>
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
                    return new AppResponses<Dictionary<string, int>?>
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
                    return new AppResponses<Dictionary<string, int>?>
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
                        CHARACTER_MAXIMUM_LENGTH AS MaxLength
                    FROM information_schema.columns
                    WHERE table_schema = DATABASE()
                      AND table_name = @tableName;
                    """;

                var columnas = (await conn.QueryAsync<ColumnLengthRow>(sqlColumnas, new { tableName = tablaPlantilla })).ToList();
                var longitudes = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase);

                foreach (var column in columnas)
                {
                    if (column == null || string.IsNullOrWhiteSpace(column.ColumnName))
                    {
                        continue;
                    }

                    if (column.MaxLength.HasValue && column.MaxLength.Value > 0)
                    {
                        longitudes[column.ColumnName.Trim()] = column.MaxLength.Value;
                    }
                }

                foreach (var campoDinamico in detallePlantilla ?? [])
                {
                    if (campoDinamico == null || string.IsNullOrWhiteSpace(campoDinamico.Campo_Plantilla))
                    {
                        continue;
                    }

                    if (campoDinamico.tam_campo > 0)
                    {
                        longitudes[campoDinamico.Campo_Plantilla.Trim()] = campoDinamico.tam_campo;
                    }
                }

                if (longitudes.Count == 0)
                {
                    return new AppResponses<Dictionary<string, int>?>
                    {
                        success = true,
                        message = "Sin resultados",
                        errors = [],
                        data = null
                    };
                }

                return new AppResponses<Dictionary<string, int>?>
                {
                    success = true,
                    message = "OK",
                    errors = [],
                    data = longitudes
                };
            }
            catch (Exception ex)
            {
                return new AppResponses<Dictionary<string, int>?>
                {
                    success = false,
                    message = "Error consultando longitud de campos",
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

        private sealed class ColumnLengthRow
        {
            public string ColumnName { get; set; } = string.Empty;
            public int? MaxLength { get; set; }
        }
    }
}
