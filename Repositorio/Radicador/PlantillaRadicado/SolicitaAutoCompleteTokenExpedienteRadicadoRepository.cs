using MiApp.DTOs.DTOs.Errors;
using MiApp.DTOs.DTOs.General;
using MiApp.DTOs.DTOs.Utilidades;
using MiApp.Repository.DataAccess;
using MiApp.Repository.Repositorio.DataAccess;

namespace MiApp.Repository.Repositorio.Radicador.PlantillaRadicado
{
    public interface ISolicitaAutoCompleteTokenExpedienteRadicadoRepository
    {
        /// <summary>
        /// Consulta coincidencias para token de expediente sobre la tabla expediente_archivo.
        /// </summary>
        /// <param name="parameterAutoComplete">Parametros del autocomplete enviados por frontend.</param>
        /// <param name="defaultDbAlias">Alias de base de datos recibido desde claims.</param>
        /// <returns>Lista de rowTomSelect envuelta en AppResponses.</returns>
        Task<AppResponses<List<rowTomSelect>>> SolicitaAutoCompleteTokenExpedienteRadicadoRepositoryAsync(
            ParameterAutoComplete parameterAutoComplete,
            string defaultDbAlias);
    }

    public sealed class SolicitaAutoCompleteTokenExpedienteRadicadoRepository : ISolicitaAutoCompleteTokenExpedienteRadicadoRepository
    {
        private readonly IDapperCrudEngine _daperCrudEngine;

        public SolicitaAutoCompleteTokenExpedienteRadicadoRepository(IDapperCrudEngine daperCrudEngine)
        {
            _daperCrudEngine = daperCrudEngine;
        }

        /// <inheritdoc />
        public async Task<AppResponses<List<rowTomSelect>>> SolicitaAutoCompleteTokenExpedienteRadicadoRepositoryAsync(
            ParameterAutoComplete parameterAutoComplete,
            string defaultDbAlias)
        {
            try
            {
                if (parameterAutoComplete == null)
                {
                    return Validation("parameterAutoComplete", "ParameterAutoComplete requerido");
                }

                if (string.IsNullOrWhiteSpace(defaultDbAlias))
                {
                    return Validation("defaultDbAlias", "DefaultDbAlias requerido");
                }

                var textoBuscado = parameterAutoComplete.TextoBuscado?.Trim() ?? string.Empty;
                var queryOptions = new QueryOptions
                {
                    TableName = "expediente_archivo",
                    Columns =
                    [
                        "ID_EXPEDIENTE",
                        "CODIGO_UNICO",
                        "ALEAS_EXPEDIENTE",
                        "NOMBRE_PERSONA_EXPEDIENTE",
                        "IDENTIFICACION_PERSONA_EXPEDIENTE",
                        "NOMBRE_RESPONSABLE_EXPEDIENTE",
                        "IDENFICACION_RESPONSABLE_EXPEDIENTE"
                    ],
                    UseLikeOperator = true,
                    UseOrOperator = true,
                    Limit = 50,
                    DefaultAlias = defaultDbAlias,
                    Filters = new Dictionary<string, object>
                    {
                        ["CODIGO_UNICO"] = textoBuscado,
                        ["ALEAS_EXPEDIENTE"] = textoBuscado,
                        ["NOMBRE_PERSONA_EXPEDIENTE"] = textoBuscado,
                        ["IDENTIFICACION_PERSONA_EXPEDIENTE"] = textoBuscado,
                        ["NOMBRE_RESPONSABLE_EXPEDIENTE"] = textoBuscado,
                        ["IDENFICACION_RESPONSABLE_EXPEDIENTE"] = textoBuscado
                    },
                    OrderByFields =
                    [
                        new OrderByField
                        {
                            Column = "CODIGO_UNICO",
                            Direction = "DESC"
                        }
                    ]
                };

                var rest = await _daperCrudEngine.GetAllAsync<ExpedienteAutoCompleteRow>(queryOptions);
                if (rest == null || !rest.Success)
                {
                    return new AppResponses<List<rowTomSelect>>
                    {
                        success = false,
                        message = "Error ejecutando la consulta de autocomplete token expediente",
                        data = [],
                        errors = new[]
                        {
                            new AppError
                            {
                                Type = "Technical",
                                Field = "SolicitaAutoCompleteTokenExpedienteRadicadoRepositoryAsync",
                                Message = rest?.Message ?? "Respuesta nula del motor Dapper"
                            }
                        }
                    };
                }

                var rows = rest.Data?.ToList() ?? [];
                if (rows.Count == 0)
                {
                    return new AppResponses<List<rowTomSelect>>
                    {
                        success = true,
                        message = "Sin resultados",
                        data = null!,
                        errors = []
                    };
                }

                var lista = rows
                    .Where(x => MatchesSearch(x, textoBuscado))
                    .Where(x => x.ID_EXPEDIENTE > 0 && !string.IsNullOrWhiteSpace(x.CODIGO_UNICO))
                    .Select(x => new rowTomSelect
                    {
                        idValue = x.ID_EXPEDIENTE,
                        texValue = x.CODIGO_UNICO,
                        textValueDescritipo = x.ALEAS_EXPEDIENTE ?? string.Empty
                    })
                    .GroupBy(x => x.idValue)
                    .Select(g => g.First())
                    .OrderBy(x => MatchPriority(x, textoBuscado))
                    .ThenBy(x => x.texValue, StringComparer.OrdinalIgnoreCase)
                    .ToList();

                if (lista.Count == 0)
                {
                    return new AppResponses<List<rowTomSelect>>
                    {
                        success = true,
                        message = "Sin resultados",
                        data = null!,
                        errors = []
                    };
                }

                return new AppResponses<List<rowTomSelect>>
                {
                    success = true,
                    message = "OK",
                    data = lista,
                    errors = []
                };
            }
            catch (Exception ex)
            {
                return new AppResponses<List<rowTomSelect>>
                {
                    success = false,
                    message = "Error en SolicitaAutoCompleteTokenExpedienteRadicadoRepository",
                    data = [],
                    errors = new[]
                    {
                        new AppError
                        {
                            Type = "Technical",
                            Field = "SolicitaAutoCompleteTokenExpedienteRadicadoRepositoryAsync",
                            Message = ex.Message
                        }
                    }
                };
            }
        }

        private static AppResponses<List<rowTomSelect>> Validation(string field, string message)
        {
            return new AppResponses<List<rowTomSelect>>
            {
                success = false,
                message = message,
                data = [],
                errors = new[]
                {
                    new AppError
                    {
                        Type = "Validation",
                        Field = field,
                        Message = message
                    }
                }
            };
        }

        private static bool MatchesSearch(ExpedienteAutoCompleteRow row, string textoBuscado)
        {
            if (string.IsNullOrWhiteSpace(textoBuscado))
            {
                return true;
            }

            var value = textoBuscado.Trim();
            return ContainsIgnoreCase(row.CODIGO_UNICO, value)
                || ContainsIgnoreCase(row.ALEAS_EXPEDIENTE, value);
        }

        private static bool ContainsIgnoreCase(string? source, string value)
        {
            return !string.IsNullOrWhiteSpace(source)
                && source.Contains(value, StringComparison.OrdinalIgnoreCase);
        }

        private static int MatchPriority(rowTomSelect row, string textoBuscado)
        {
            if (string.IsNullOrWhiteSpace(textoBuscado))
            {
                return 1;
            }

            var value = textoBuscado.Trim();
            var texValue = row.texValue?.Trim() ?? string.Empty;
            var aliasValue = row.textValueDescritipo?.Trim() ?? string.Empty;

            if (string.Equals(texValue, value, StringComparison.OrdinalIgnoreCase)
                || string.Equals(aliasValue, value, StringComparison.OrdinalIgnoreCase))
            {
                return 0;
            }

            return 1;
        }

        private sealed class ExpedienteAutoCompleteRow
        {
            public int ID_EXPEDIENTE { get; set; }
            public string CODIGO_UNICO { get; set; } = string.Empty;
            public string? ALEAS_EXPEDIENTE { get; set; }
            public string? NOMBRE_PERSONA_EXPEDIENTE { get; set; }
            public string? IDENTIFICACION_PERSONA_EXPEDIENTE { get; set; }
            public string? NOMBRE_RESPONSABLE_EXPEDIENTE { get; set; }
            public string? IDENFICACION_RESPONSABLE_EXPEDIENTE { get; set; }
        }
    }
}
