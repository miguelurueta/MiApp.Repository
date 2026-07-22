using MiApp.DTOs.DTOs.Radicacion.PlantillaValidacion;
using MiApp.Repository.DataAccess;
using MiApp.Repository.ErrorController;
using System.Text.RegularExpressions;

namespace MiApp.Repository.Repositorio.Radicador.PlantillaValidacion
{
    public interface ITercerosPlantillaValidacionRepository
    {
        Task<AppResponse<TerceroScriptFormularioDataDto>> SolicitaScriptFormularioAsync(
            int idScript,
            string defaultDbAlias);

        Task<AppResponse<List<object>>> SolicitaValoresRegistroAsync(
            string nombrePlantillaValidacion,
            string campoPrimaryKey,
            int idRegistro,
            IReadOnlyCollection<string> columnas,
            string defaultDbAlias);

        Task<AppResponse<int>> CrearRegistroAsync(
            string nombrePlantillaValidacion,
            string campoPrimaryKey,
            IReadOnlyDictionary<string, object?> campos,
            IReadOnlyCollection<CAMPOS_PLANTILLA_VALIDACION_PQR> metadata,
            string defaultDbAlias,
            string usuario);

        Task<AppResponse<bool>> ActualizarRegistroAsync(
            string nombrePlantillaValidacion,
            string campoPrimaryKey,
            int idRegistro,
            IReadOnlyDictionary<string, object?> campos,
            IReadOnlyCollection<CAMPOS_PLANTILLA_VALIDACION_PQR> metadata,
            string defaultDbAlias,
            string usuario);
    }

    public sealed class TercerosPlantillaValidacionRepository : ITercerosPlantillaValidacionRepository
    {
        private readonly IDapperCrudEngine _dapperCrudEngine;

        public TercerosPlantillaValidacionRepository(IDapperCrudEngine dapperCrudEngine)
        {
            _dapperCrudEngine = dapperCrudEngine;
        }

        public async Task<AppResponse<TerceroScriptFormularioDataDto>> SolicitaScriptFormularioAsync(
            int idScript,
            string defaultDbAlias)
        {
            var result = new QueryResult<TerceroScriptFormularioDataDto>();

            try
            {
                var options = new QueryOptions
                {
                    TableName = "ra_script_actividades rsa",
                    Columns = new List<string>
                    {
                        "rsa.Id_Script AS IdScript",
                        "rsa.NOMBRE_CAMPO AS NombreCampo",
                        "rsa.TIPO_SCRIPT AS TipoScript",
                        "rsp.Plantilla_Validacion_Id_Plantilla_Validacion AS IdPlantillaValidacion",
                        "pv.Nombre_Plantilla AS NombrePlantillaValidacion",
                        "rsa.Estado_Script AS EstadoScript",
                        "pv.Estado_Plantilla AS EstadoPlantilla"
                    },
                    Joins = new List<string>
                    {
                        @"INNER JOIN relacion_script_plantilla rsp
                          ON rsp.script_actividades_id_script = rsa.Id_Script",
                        @"INNER JOIN plantilla_validacion pv
                          ON pv.Id_Plantilla_Validacion = rsp.Plantilla_Validacion_Id_Plantilla_Validacion"
                    },
                    Filters = new Dictionary<string, object>
                    {
                        { "rsa.Id_Script", idScript },
                        { "rsa.Estado_Script", 1 },
                        { "pv.Estado_Plantilla", 1 }
                    },
                    Limit = 1,
                    DefaultAlias = defaultDbAlias
                };

                result = await _dapperCrudEngine.GetAllAsync<TerceroScriptFormularioDataDto>(options);

                if (!result.Success)
                {
                    return new AppResponse<TerceroScriptFormularioDataDto>
                    {
                        Success = false,
                        Message = "Error consultando script de formulario de tercero",
                        ErrorMessage = result.ErrorMessage,
                        Data = null,
                        Meta = AppMetaBuilder.Build(result, 0, 0, nameof(SolicitaScriptFormularioAsync), string.Empty)
                    };
                }

                if (result.Data == null || !result.Data.Any())
                {
                    return new AppResponse<TerceroScriptFormularioDataDto>
                    {
                        Success = true,
                        Message = "NO_RECORD_FOUND",
                        Data = null,
                        Meta = AppMetaBuilder.Build(result, 0, 0, nameof(SolicitaScriptFormularioAsync), string.Empty)
                    };
                }

                return new AppResponse<TerceroScriptFormularioDataDto>
                {
                    Success = true,
                    Message = "YES",
                    Data = result.Data.First(),
                    Meta = AppMetaBuilder.Build(result, 1, 1, nameof(SolicitaScriptFormularioAsync), string.Empty)
                };
            }
            catch (Exception ex)
            {
                return new AppResponse<TerceroScriptFormularioDataDto>
                {
                    Success = false,
                    Message = "Error consultando script de formulario de tercero",
                    ErrorMessage = ex.Message,
                    Data = null,
                    Meta = AppMetaBuilder.Build(result, 0, 0, nameof(SolicitaScriptFormularioAsync), string.Empty)
                };
            }
        }

        public async Task<AppResponse<List<object>>> SolicitaValoresRegistroAsync(
            string nombrePlantillaValidacion,
            string campoPrimaryKey,
            int idRegistro,
            IReadOnlyCollection<string> columnas,
            string defaultDbAlias)
        {
            var result = new QueryResult<object>();

            try
            {
                var safeColumns = columnas
                    .Where(x => !string.IsNullOrWhiteSpace(x))
                    .Select(x => x.Trim())
                    .Distinct(StringComparer.OrdinalIgnoreCase)
                    .ToList();

                if (!safeColumns.Any(x => string.Equals(x, campoPrimaryKey, StringComparison.OrdinalIgnoreCase)))
                {
                    safeColumns.Insert(0, campoPrimaryKey);
                }

                var options = new QueryOptions
                {
                    TableName = nombrePlantillaValidacion,
                    Columns = safeColumns,
                    Filters = new Dictionary<string, object>
                    {
                        { campoPrimaryKey, idRegistro }
                    },
                    DefaultAlias = defaultDbAlias
                };

                result = await _dapperCrudEngine.GetAllAsync<object>(options);

                if (!result.Success)
                {
                    return new AppResponse<List<object>>
                    {
                        Success = false,
                        Message = "Error consultando registro de tercero",
                        ErrorMessage = result.ErrorMessage,
                        Data = null,
                        Meta = AppMetaBuilder.Build(result, 0, 0, nameof(SolicitaValoresRegistroAsync), string.Empty)
                    };
                }

                return new AppResponse<List<object>>
                {
                    Success = true,
                    Message = "YES",
                    Data = result.Data?.ToList() ?? new List<object>(),
                    Meta = AppMetaBuilder.Build(result, result.Data?.Count() ?? 0, 1, nameof(SolicitaValoresRegistroAsync), string.Empty)
                };
            }
            catch (Exception ex)
            {
                return new AppResponse<List<object>>
                {
                    Success = false,
                    Message = "Error consultando registro de tercero",
                    ErrorMessage = ex.Message,
                    Data = null,
                    Meta = AppMetaBuilder.Build(result, 0, 0, nameof(SolicitaValoresRegistroAsync), string.Empty)
                };
            }
        }

        public async Task<AppResponse<int>> CrearRegistroAsync(
            string nombrePlantillaValidacion,
            string campoPrimaryKey,
            IReadOnlyDictionary<string, object?> campos,
            IReadOnlyCollection<CAMPOS_PLANTILLA_VALIDACION_PQR> metadata,
            string defaultDbAlias,
            string usuario)
        {
            var result = new QueryResult<int>();

            try
            {
                ValidateIdentifier(nombrePlantillaValidacion, nameof(nombrePlantillaValidacion));
                ValidateIdentifier(campoPrimaryKey, nameof(campoPrimaryKey));

                var metadataByName = metadata
                    .Where(x => !string.IsNullOrWhiteSpace(x.Nombre_Campo))
                    .ToDictionary(x => x.Nombre_Campo.Trim(), StringComparer.OrdinalIgnoreCase);

                var tieneIdentificacionEnRequest = metadataByName.Values.Any(campo =>
                    campo.Campo_Iidenti_pqr == 1 &&
                    !string.IsNullOrWhiteSpace(campo.Nombre_Campo) &&
                    campos.TryGetValue(campo.Nombre_Campo.Trim(), out var valor) &&
                    valor != null &&
                    !string.IsNullOrWhiteSpace(valor.ToString()));

                var values = new Dictionary<string, object>(StringComparer.OrdinalIgnoreCase);
                var fieldRules = new List<CampoParameterRegla>();

                foreach (var entry in campos)
                {
                    if (!metadataByName.TryGetValue(entry.Key, out var campo) ||
                        string.Equals(entry.Key, campoPrimaryKey, StringComparison.OrdinalIgnoreCase))
                    {
                        continue;
                    }

                    var fieldName = campo.Nombre_Campo.Trim();
                    ValidateIdentifier(fieldName, nameof(campos));
                    values[fieldName] = entry.Value ?? DBNull.Value;
                    fieldRules.Add(new CampoParameterRegla
                    {
                        Nombre = fieldName,
                        CampoTipo = new CampoTipo
                        {
                            Tipo = string.IsNullOrWhiteSpace(campo.Tipo_Campo) ? "string" : campo.Tipo_Campo,
                            EsUnico = EsCampoUnicoParaTercero(campo, tieneIdentificacionEnRequest)
                        },
                        Reglas = campo.Obligatorio_Campo == 1
                            ? new List<string> { "required" }
                            : new List<string>()
                    });
                }

                var options = new QueryOptions
                {
                    TableName = nombrePlantillaValidacion,
                    DefaultAlias = defaultDbAlias,
                    CampoParameterRegla = fieldRules,
                    ReglasValidacionCampo = values,
                    UseValidateCampos = true
                };

                result = await _dapperCrudEngine.InsertDynamicWithValidationAsync(
                    options,
                    usuario,
                    returnKey: true,
                    keyName: campoPrimaryKey);

                if (!result.Success)
                {
                    return new AppResponse<int>
                    {
                        Success = false,
                        Message = result.Message,
                        ErrorMessage = result.ErrorMessage,
                        Data = result.Data?.FirstOrDefault() ?? 0,
                        Meta = AppMetaBuilder.Build(result, 0, 0, nameof(CrearRegistroAsync), string.Empty, result.ValidationErrors)
                    };
                }

                return new AppResponse<int>
                {
                    Success = true,
                    Message = "YES",
                    Data = result.Data?.FirstOrDefault() ?? 0,
                    Meta = AppMetaBuilder.Build(result, 1, 1, nameof(CrearRegistroAsync), string.Empty)
                };
            }
            catch (Exception ex)
            {
                return new AppResponse<int>
                {
                    Success = false,
                    Message = "Error creando registro de tercero",
                    ErrorMessage = ex.Message,
                    Data = 0,
                    Meta = AppMetaBuilder.Build(result, 0, 0, nameof(CrearRegistroAsync), string.Empty)
                };
            }
        }

        public async Task<AppResponse<bool>> ActualizarRegistroAsync(
            string nombrePlantillaValidacion,
            string campoPrimaryKey,
            int idRegistro,
            IReadOnlyDictionary<string, object?> campos,
            IReadOnlyCollection<CAMPOS_PLANTILLA_VALIDACION_PQR> metadata,
            string defaultDbAlias,
            string usuario)
        {
            var result = new QueryResult<bool>();

            try
            {
                ValidateIdentifier(nombrePlantillaValidacion, nameof(nombrePlantillaValidacion));
                ValidateIdentifier(campoPrimaryKey, nameof(campoPrimaryKey));

                if (idRegistro <= 0)
                {
                    throw new ArgumentException("idRegistro debe ser mayor que cero.", nameof(idRegistro));
                }

                var metadataByName = metadata
                    .Where(x => !string.IsNullOrWhiteSpace(x.Nombre_Campo))
                    .ToDictionary(x => x.Nombre_Campo.Trim(), StringComparer.OrdinalIgnoreCase);

                var tieneIdentificacionEnRequest = metadataByName.Values.Any(campo =>
                    campo.Campo_Iidenti_pqr == 1 &&
                    !string.IsNullOrWhiteSpace(campo.Nombre_Campo) &&
                    campos.TryGetValue(campo.Nombre_Campo.Trim(), out var valor) &&
                    valor != null &&
                    !string.IsNullOrWhiteSpace(valor.ToString()));

                var values = new Dictionary<string, object>(StringComparer.OrdinalIgnoreCase);
                var fieldRules = new List<CampoParameterRegla>();

                foreach (var entry in campos)
                {
                    if (!metadataByName.TryGetValue(entry.Key, out var campo) ||
                        string.Equals(entry.Key, campoPrimaryKey, StringComparison.OrdinalIgnoreCase))
                    {
                        continue;
                    }

                    var fieldName = campo.Nombre_Campo.Trim();
                    ValidateIdentifier(fieldName, nameof(campos));
                    values[fieldName] = entry.Value ?? DBNull.Value;
                    fieldRules.Add(new CampoParameterRegla
                    {
                        Nombre = fieldName,
                        CampoTipo = new CampoTipo
                        {
                            Tipo = string.IsNullOrWhiteSpace(campo.Tipo_Campo) ? "string" : campo.Tipo_Campo,
                            EsUnico = EsCampoUnicoParaTercero(campo, tieneIdentificacionEnRequest)
                        },
                        Reglas = campo.Obligatorio_Campo == 1
                            ? new List<string> { "required" }
                            : new List<string>()
                    });
                }

                var options = new QueryOptions
                {
                    TableName = nombrePlantillaValidacion,
                    DefaultAlias = defaultDbAlias,
                    Filters = new Dictionary<string, object>
                    {
                        { campoPrimaryKey, idRegistro }
                    },
                    CampoParameterRegla = fieldRules,
                    ReglasValidacionCampo = values,
                    UseValidateCampos = true
                };

                result = await _dapperCrudEngine.UpdateDynamicWithValidationAsync(
                    options,
                    usuario);

                if (!result.Success)
                {
                    return new AppResponse<bool>
                    {
                        Success = false,
                        Message = result.Message,
                        ErrorMessage = result.ErrorMessage,
                        Data = result.Data?.FirstOrDefault() ?? false,
                        Meta = AppMetaBuilder.Build(result, 0, 0, nameof(ActualizarRegistroAsync), string.Empty, result.ValidationErrors)
                    };
                }

                return new AppResponse<bool>
                {
                    Success = true,
                    Message = "YES",
                    Data = result.Data?.FirstOrDefault() ?? false,
                    Meta = AppMetaBuilder.Build(result, result.TotalRecords ?? 0, 1, nameof(ActualizarRegistroAsync), string.Empty)
                };
            }
            catch (Exception ex)
            {
                return new AppResponse<bool>
                {
                    Success = false,
                    Message = "Error actualizando registro de tercero",
                    ErrorMessage = ex.Message,
                    Data = false,
                    Meta = AppMetaBuilder.Build(result, 0, 0, nameof(ActualizarRegistroAsync), string.Empty)
                };
            }
        }

        private static void ValidateIdentifier(string value, string field)
        {
            if (string.IsNullOrWhiteSpace(value) ||
                !Regex.IsMatch(value.Trim(), @"^[A-Za-z_][A-Za-z0-9_]*$"))
            {
                throw new ArgumentException($"Identificador invalido: {field}");
            }
        }

        private static bool EsCampoUnicoParaTercero(
            CAMPOS_PLANTILLA_VALIDACION_PQR campo,
            bool tieneIdentificacionEnRequest)
        {
            if (campo.Unico_campo == 1 || campo.Campo_Iidenti_pqr == 1)
            {
                return true;
            }

            return campo.Campo_nombre_pqr == 1 && !tieneIdentificacionEnRequest;
        }
    }
}
