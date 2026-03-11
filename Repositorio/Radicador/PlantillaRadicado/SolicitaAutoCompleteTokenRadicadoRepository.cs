using MiApp.DTOs.DTOs.Errors;
using MiApp.DTOs.DTOs.General;
using MiApp.DTOs.DTOs.Utilidades;
using MiApp.Repository.DataAccess;
using MiApp.Repository.Repositorio.DataAccess;
using System.Text.RegularExpressions;

namespace MiApp.Repository.Repositorio.Radicador.PlantillaRadicado
{
    public interface ISolicitaAutoCompleteTokenRadicadoRepository
    {
        /// <summary>
        /// Consulta coincidencias de token de radicado en la plantilla indicada usando el campo consecutivo_rad.
        /// </summary>
        /// <param name="parameterAutoComplete">Parametros del autocomplete enviados por el frontend.</param>
        /// <param name="nombrePlantilla">Nombre de la tabla de plantilla radicado resuelta por backend.</param>
        /// <param name="defaultDbAlias">Alias de base de datos enviado por claims.</param>
        /// <returns>Resultado envuelto en AppResponses con la lista de coincidencias.</returns>
        Task<AppResponses<List<rowTomSelect>>> SolicitaAutoCompleteTokenRadicadoRepositoryAsync(
            ParameterAutoComplete parameterAutoComplete,
            string nombrePlantilla,
            string defaultDbAlias);
    }

    public sealed class SolicitaAutoCompleteTokenRadicadoRepository : ISolicitaAutoCompleteTokenRadicadoRepository
    {
        private readonly IDapperCrudEngine _daperCrudEngine;

        public SolicitaAutoCompleteTokenRadicadoRepository(IDapperCrudEngine daperCrudEngine)
        {
            _daperCrudEngine = daperCrudEngine;
        }

        /// <inheritdoc />
        public async Task<AppResponses<List<rowTomSelect>>> SolicitaAutoCompleteTokenRadicadoRepositoryAsync(
            ParameterAutoComplete parameterAutoComplete,
            string nombrePlantilla,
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

                if (string.IsNullOrWhiteSpace(nombrePlantilla))
                {
                    return Validation("NombrePlantilla", "NombrePlantilla requerido");
                }

                var tableName = nombrePlantilla.Trim();
                if (!Regex.IsMatch(tableName, "^[A-Za-z0-9_]+$"))
                {
                    return Validation("NombrePlantilla", "NombrePlantilla invalido");
                }

                var textoBuscado = parameterAutoComplete.TextoBuscado?.Trim() ?? string.Empty;
                var queryOptions = new QueryOptions
                {
                    TableName = tableName,
                    Columns = ["consecutivo_rad"],
                    UseLikeOperator = true,
                    Limit = 50,
                    DefaultAlias = defaultDbAlias,
                    Filters = new Dictionary<string, object>
                    {
                        ["consecutivo_rad"] = textoBuscado
                    },
                    OrderByFields = new List<OrderByField>
                    {
                        new OrderByField
                        {
                            Column = "consecutivo_rad",
                            Direction = "DESC"
                        }
                    }
                };

                var rest = await _daperCrudEngine.GetAllAsync<object>(queryOptions);
                if (rest == null || !rest.Success)
                {
                    return new AppResponses<List<rowTomSelect>>
                    {
                        success = false,
                        message = "Error ejecutando la consulta de autocomplete token radicado",
                        data = [],
                        errors = new[]
                        {
                            new AppError
                            {
                                Type = "Technical",
                                Field = "SolicitaAutoCompleteTokenRadicadoRepositoryAsync",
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
                    .Select(MapToTomSelect)
                    .Where(x => !string.IsNullOrWhiteSpace(x.texValue))
                    .GroupBy(x => x.texValue, StringComparer.OrdinalIgnoreCase)
                    .Select(g => g.First())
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
                    message = "Error en SolicitaAutoCompleteTokenRadicadoRepository",
                    data = [],
                    errors = new[]
                    {
                        new AppError
                        {
                            Type = "Technical",
                            Field = "SolicitaAutoCompleteTokenRadicadoRepositoryAsync",
                            Message = ex.Message
                        }
                    }
                };
            }
        }

        private static rowTomSelect MapToTomSelect(object row)
        {
            string valor = string.Empty;
            if (row is IDictionary<string, object> dict)
            {
                if (dict.TryGetValue("consecutivo_rad", out var raw) && raw != null)
                {
                    valor = raw.ToString() ?? string.Empty;
                }
            }

            return new rowTomSelect
            {
                idValue = 0,
                texValue = valor,
                textValueDescritipo = string.Empty
            };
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
    }
}
