using MiApp.DTOs.DTOs.Radicacion.PlantillaValidacion;
using MiApp.Models.Models.Radicacion.PlantillaValidacion;
using MiApp.Repository.DataAccess;
using MiApp.Repository.ErrorController;
using System.Text.RegularExpressions;

namespace MiApp.Repository.Repositorio.Radicador.PlantillaValidacion
{
    public interface ITercerosDuplicidadReglasRepository
    {
        Task<AppResponse<IReadOnlyList<TerceroReglaDuplicidad>>> ObtenerReglasActivasAsync(
            long idPlantillaValidacion,
            string defaultDbAlias,
            string requestId);

        Task<AppResponse<IReadOnlyList<TerceroDuplicidadCandidateRow>>> BuscarCandidatosAsync(
            string nombrePlantillaValidacion,
            string campoPrimaryKey,
            IReadOnlyCollection<CAMPOS_PLANTILLA_VALIDACION_PQR> metadata,
            IReadOnlyCollection<TerceroDuplicidadConsultaCampo> camposConsulta,
            string defaultDbAlias,
            int? excluirIdRegistro,
            string requestId);
    }

    public sealed class TercerosDuplicidadReglasRepository : ITercerosDuplicidadReglasRepository
    {
        private const int CandidateLimit = 1000;
        private readonly IDapperCrudEngine _dapperCrudEngine;

        public TercerosDuplicidadReglasRepository(IDapperCrudEngine dapperCrudEngine)
        {
            _dapperCrudEngine = dapperCrudEngine;
        }

        public async Task<AppResponse<IReadOnlyList<TerceroReglaDuplicidad>>> ObtenerReglasActivasAsync(
            long idPlantillaValidacion,
            string defaultDbAlias,
            string requestId)
        {
            var reglasResult = new QueryResult<TerceroReglaDuplicidadRow>();

            try
            {
                if (idPlantillaValidacion <= 0)
                {
                    throw new ArgumentException("idPlantillaValidacion debe ser mayor que cero.", nameof(idPlantillaValidacion));
                }

                var reglasOptions = new QueryOptions
                {
                    TableName = "ra_tercero_regla_duplicidad",
                    Columns = new List<string>
                    {
                        "id_regla_duplicidad AS IdReglaDuplicidad",
                        "plantilla_validacion_id_plantilla_validacion AS IdPlantillaValidacion",
                        "codigo_regla AS CodigoRegla",
                        "nombre_regla AS NombreRegla",
                        "tipo_regla AS TipoRegla",
                        "accion AS Accion",
                        "prioridad AS Prioridad",
                        "activo AS Estado"
                    },
                    Filters = new Dictionary<string, object>
                    {
                        ["plantilla_validacion_id_plantilla_validacion"] = idPlantillaValidacion,
                        ["activo"] = 1
                    },
                    OrderByFields = new List<OrderByField>
                    {
                        new() { Column = "prioridad", Direction = "ASC" },
                        new() { Column = "id_regla_duplicidad", Direction = "ASC" }
                    },
                    DefaultAlias = defaultDbAlias
                };

                reglasResult = await _dapperCrudEngine.GetAllAsync<TerceroReglaDuplicidadRow>(reglasOptions);
                if (!reglasResult.Success)
                {
                    return Error<IReadOnlyList<TerceroReglaDuplicidad>>(reglasResult, nameof(ObtenerReglasActivasAsync));
                }

                var reglas = (reglasResult.Data ?? Enumerable.Empty<TerceroReglaDuplicidadRow>())
                    .Select(x => new TerceroReglaDuplicidad
                    {
                        IdReglaDuplicidad = x.IdReglaDuplicidad,
                        IdPlantillaValidacion = x.IdPlantillaValidacion,
                        CodigoRegla = x.CodigoRegla ?? string.Empty,
                        NombreRegla = x.NombreRegla ?? string.Empty,
                        TipoRegla = x.TipoRegla ?? string.Empty,
                        Accion = x.Accion ?? string.Empty,
                        Prioridad = x.Prioridad,
                        Estado = x.Estado
                    })
                    .ToList();

                if (reglas.Count == 0)
                {
                    return Ok<IReadOnlyList<TerceroReglaDuplicidad>>(Array.Empty<TerceroReglaDuplicidad>(), reglasResult, nameof(ObtenerReglasActivasAsync));
                }

                var reglasIds = reglas.Select(x => x.IdReglaDuplicidad).ToList();
                var camposOptions = new QueryOptions
                {
                    TableName = "ra_tercero_regla_duplicidad_campo rdc",
                    RawSelect = string.Join(", ", new[]
                    {
                        "rdc.id_regla_duplicidad_campo AS IdReglaDuplicidadCampo",
                        "rdc.id_regla_duplicidad AS IdReglaDuplicidad",
                        "rdc.id_campo_plantilla AS IdCampoPlantilla",
                        "cpv.Nombre_Campo AS NombreCampo",
                        "rdc.orden_llave AS OrdenCampo",
                        "rdc.codigo_normalizador AS CodigoNormalizador",
                        "rdc.codigo_comparador AS CodigoComparador",
                        "rdc.requiere_unico_campo AS RequiereUnicoCampo",
                        "rdc.peso AS Peso",
                        "rdc.activo AS Estado"
                    }),
                    Joins = new List<string>
                    {
                        "INNER JOIN campos_plantilla_validacion cpv ON cpv.Id_campo_Plantilla = rdc.id_campo_plantilla"
                    },
                    RawConditions = new List<string>
                    {
                        $"WHERE rdc.activo = 1 AND rdc.id_regla_duplicidad IN ({string.Join(",", reglasIds)})"
                    },
                    OrderByFields = new List<OrderByField>
                    {
                        new() { Column = "rdc.id_regla_duplicidad", Direction = "ASC" },
                        new() { Column = "rdc.orden_llave", Direction = "ASC" }
                    },
                    DefaultAlias = defaultDbAlias
                };

                var camposResult = await _dapperCrudEngine.GetAllAsync<TerceroReglaDuplicidadCampo>(camposOptions);
                if (!camposResult.Success)
                {
                    return Error<IReadOnlyList<TerceroReglaDuplicidad>, TerceroReglaDuplicidadCampo>(camposResult, nameof(ObtenerReglasActivasAsync));
                }

                var camposByRegla = (camposResult.Data ?? Enumerable.Empty<TerceroReglaDuplicidadCampo>())
                    .GroupBy(x => x.IdReglaDuplicidad)
                    .ToDictionary(x => x.Key, x => x.ToList());

                foreach (var regla in reglas)
                {
                    regla.Campos = camposByRegla.TryGetValue(regla.IdReglaDuplicidad, out var campos)
                        ? campos
                        : new List<TerceroReglaDuplicidadCampo>();
                }

                return Ok<IReadOnlyList<TerceroReglaDuplicidad>>(reglas, reglasResult, nameof(ObtenerReglasActivasAsync));
            }
            catch (Exception ex)
            {
                return new AppResponse<IReadOnlyList<TerceroReglaDuplicidad>>
                {
                    Success = false,
                    Message = "Error consultando reglas de duplicidad de tercero",
                    ErrorMessage = ex.Message,
                    Data = Array.Empty<TerceroReglaDuplicidad>(),
                    Meta = AppMetaBuilder.Build(reglasResult, 0, 0, nameof(ObtenerReglasActivasAsync), requestId)
                };
            }
        }

        public async Task<AppResponse<IReadOnlyList<TerceroDuplicidadCandidateRow>>> BuscarCandidatosAsync(
            string nombrePlantillaValidacion,
            string campoPrimaryKey,
            IReadOnlyCollection<CAMPOS_PLANTILLA_VALIDACION_PQR> metadata,
            IReadOnlyCollection<TerceroDuplicidadConsultaCampo> camposConsulta,
            string defaultDbAlias,
            int? excluirIdRegistro,
            string requestId)
        {
            var result = new QueryResult<object>();

            try
            {
                ValidateIdentifier(nombrePlantillaValidacion, nameof(nombrePlantillaValidacion));
                ValidateIdentifier(campoPrimaryKey, nameof(campoPrimaryKey));

                var metadataFields = metadata
                    .Where(x => !string.IsNullOrWhiteSpace(x.Nombre_Campo))
                    .Select(x => x.Nombre_Campo.Trim())
                    .ToHashSet(StringComparer.OrdinalIgnoreCase);

                var requestedFields = camposConsulta
                    .Select(x => x.NombreCampo?.Trim() ?? string.Empty)
                    .Where(x => !string.IsNullOrWhiteSpace(x))
                    .Distinct(StringComparer.OrdinalIgnoreCase)
                    .ToList();

                foreach (var field in requestedFields)
                {
                    ValidateIdentifier(field, nameof(camposConsulta));
                    if (!metadataFields.Contains(field))
                    {
                        throw new ArgumentException($"Campo no pertenece a la metadata de plantilla: {field}", nameof(camposConsulta));
                    }
                }

                if (requestedFields.Count == 0)
                {
                    return Ok<IReadOnlyList<TerceroDuplicidadCandidateRow>>(
                        Array.Empty<TerceroDuplicidadCandidateRow>(),
                        result,
                        nameof(BuscarCandidatosAsync));
                }

                var selectColumns = new List<string> { $"{campoPrimaryKey} AS __idRegistro" };
                selectColumns.AddRange(requestedFields.Select(field => $"{field} AS {field}"));

                var nonEmptyConditions = requestedFields
                    .Select(field => $"({field} IS NOT NULL AND TRIM({field}) <> '')")
                    .ToList();

                var rawConditions = new List<string> { $"WHERE ({string.Join(" OR ", nonEmptyConditions)})" };
                var rawParameters = new Dictionary<string, object>();

                if (excluirIdRegistro.HasValue && excluirIdRegistro.Value > 0)
                {
                    rawConditions.Add($"AND {campoPrimaryKey} <> @excluirIdRegistro");
                    rawParameters["excluirIdRegistro"] = excluirIdRegistro.Value;
                }

                var options = new QueryOptions
                {
                    TableName = nombrePlantillaValidacion,
                    RawSelect = string.Join(", ", selectColumns),
                    RawConditions = rawConditions,
                    RawParameters = rawParameters,
                    Limit = CandidateLimit,
                    DefaultAlias = defaultDbAlias
                };

                result = await _dapperCrudEngine.GetAllAsync<object>(options);
                if (!result.Success)
                {
                    return Error<IReadOnlyList<TerceroDuplicidadCandidateRow>>(result, nameof(BuscarCandidatosAsync));
                }

                var rows = (result.Data ?? Enumerable.Empty<object>())
                    .Select(row => ToCandidate(row, requestedFields))
                    .ToList();

                return Ok<IReadOnlyList<TerceroDuplicidadCandidateRow>>(rows, result, nameof(BuscarCandidatosAsync));
            }
            catch (Exception ex)
            {
                return new AppResponse<IReadOnlyList<TerceroDuplicidadCandidateRow>>
                {
                    Success = false,
                    Message = "Error consultando candidatos de duplicidad de tercero",
                    ErrorMessage = ex.Message,
                    Data = Array.Empty<TerceroDuplicidadCandidateRow>(),
                    Meta = AppMetaBuilder.Build(result, 0, 0, nameof(BuscarCandidatosAsync), requestId)
                };
            }
        }

        private static TerceroDuplicidadCandidateRow ToCandidate(object row, IReadOnlyCollection<string> requestedFields)
        {
            var values = ToDictionary(row);
            var candidate = new TerceroDuplicidadCandidateRow
            {
                IdRegistro = values.TryGetValue("__idRegistro", out var id) ? id : null
            };

            foreach (var field in requestedFields)
            {
                candidate.Valores[field] = values.TryGetValue(field, out var value) ? value : null;
            }

            return candidate;
        }

        private static Dictionary<string, object?> ToDictionary(object row)
        {
            if (row is IDictionary<string, object> dictionary)
            {
                return dictionary.ToDictionary(x => x.Key, x => (object?)x.Value, StringComparer.OrdinalIgnoreCase);
            }

            return row.GetType()
                .GetProperties()
                .ToDictionary(x => x.Name, x => x.GetValue(row), StringComparer.OrdinalIgnoreCase);
        }

        private static AppResponse<T> Ok<T>(T data, QueryResult<object> result, string method)
        {
            return new AppResponse<T>
            {
                Success = true,
                Message = "YES",
                Data = data,
                Meta = AppMetaBuilder.Build(result, result.TotalRecords ?? 0, 1, method, string.Empty)
            };
        }

        private static AppResponse<T> Ok<T>(T data, QueryResult<TerceroReglaDuplicidadRow> result, string method)
        {
            return new AppResponse<T>
            {
                Success = true,
                Message = "YES",
                Data = data,
                Meta = AppMetaBuilder.Build(result, result.TotalRecords ?? 0, 1, method, string.Empty)
            };
        }

        private static AppResponse<T> Error<T>(QueryResult<object> result, string method)
        {
            return new AppResponse<T>
            {
                Success = false,
                Message = "Error consultando duplicidad de tercero",
                ErrorMessage = result.ErrorMessage,
                Data = default!,
                Meta = AppMetaBuilder.Build(result, 0, 0, method, string.Empty)
            };
        }

        private static AppResponse<T> Error<T>(QueryResult<TerceroReglaDuplicidadRow> result, string method)
        {
            return new AppResponse<T>
            {
                Success = false,
                Message = "Error consultando reglas de duplicidad de tercero",
                ErrorMessage = result.ErrorMessage,
                Data = default!,
                Meta = AppMetaBuilder.Build(result, 0, 0, method, string.Empty)
            };
        }

        private static AppResponse<T> Error<T, TRow>(QueryResult<TRow> result, string method)
        {
            return new AppResponse<T>
            {
                Success = false,
                Message = "Error consultando duplicidad de tercero",
                ErrorMessage = result.ErrorMessage,
                Data = default!,
                Meta = AppMetaBuilder.Build(result, 0, 0, method, string.Empty)
            };
        }

        private static void ValidateIdentifier(string value, string field)
        {
            if (string.IsNullOrWhiteSpace(value) ||
                !Regex.IsMatch(value.Trim(), @"^[A-Za-z_][A-Za-z0-9_]*$"))
            {
                throw new ArgumentException($"Identificador invalido: {field}");
            }
        }

        private sealed class TerceroReglaDuplicidadRow
        {
            public int IdReglaDuplicidad { get; set; }
            public int IdPlantillaValidacion { get; set; }
            public string? CodigoRegla { get; set; }
            public string? NombreRegla { get; set; }
            public string? TipoRegla { get; set; }
            public string? Accion { get; set; }
            public int Prioridad { get; set; }
            public int Estado { get; set; }
        }
    }
}
