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

        Task<AppResponse<List<TerceroCampoAutocompleteOptionDto>>> SolicitaOpcionesAutocompleteCampoAsync(
            string nombrePlantillaValidacion,
            string nombreCampo,
            string textoBuscado,
            int limite,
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

        Task<AppResponse<bool>> EliminarRegistroAsync(
            string nombrePlantillaValidacion,
            string campoPrimaryKey,
            int idRegistro,
            string defaultDbAlias);

        Task<AppResponse<bool>> TieneGuiasEnvioAsync(
            int idRegistro,
            string defaultDbAlias);

        Task<AppResponse<List<string>>> SolicitaPlantillasRadicacionConReferenciaAsync(
            int idScript,
            int idRegistro,
            string defaultDbAlias);

        Task<AppResponse<bool>> ExisteRelacionValidacionRadicacionAsync(
            int idPlantillaValidacion,
            int idRegistro,
            string defaultDbAlias);
    }

    public sealed class TercerosPlantillaValidacionRepository : ITercerosPlantillaValidacionRepository
    {
        private const string CampoTerceroExternoRadicacion = "Destinatario_Externo_id_Dest_Ext";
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

        public async Task<AppResponse<List<TerceroCampoAutocompleteOptionDto>>> SolicitaOpcionesAutocompleteCampoAsync(
            string nombrePlantillaValidacion,
            string nombreCampo,
            string textoBuscado,
            int limite,
            string defaultDbAlias)
        {
            var result = new QueryResult<TerceroCampoAutocompleteOptionDto>();

            try
            {
                ValidateIdentifier(nombrePlantillaValidacion, nameof(nombrePlantillaValidacion));
                ValidateIdentifier(nombreCampo, nameof(nombreCampo));

                var texto = textoBuscado?.Trim() ?? string.Empty;
                if (string.IsNullOrWhiteSpace(texto))
                {
                    return new AppResponse<List<TerceroCampoAutocompleteOptionDto>>
                    {
                        Success = true,
                        Message = "YES",
                        Data = new List<TerceroCampoAutocompleteOptionDto>(),
                        Meta = AppMetaBuilder.Build(result, 0, 0, nameof(SolicitaOpcionesAutocompleteCampoAsync), string.Empty)
                    };
                }

                var effectiveLimit = Math.Clamp(limite, 1, 20);
                var options = new QueryOptions
                {
                    TableName = nombrePlantillaValidacion,
                    RawSelect = $"DISTINCT {nombreCampo} AS IdValue, {nombreCampo} AS TexValue",
                    RawConditions = new List<string>
                    {
                        $"WHERE {nombreCampo} IS NOT NULL",
                        $"AND TRIM({nombreCampo}) <> ''",
                        $"AND {nombreCampo} LIKE @textoBuscado"
                    },
                    RawParameters = new Dictionary<string, object>
                    {
                        ["textoBuscado"] = EscapeLikePrefix(texto) + "%"
                    },
                    OrderByFields = new List<OrderByField>
                    {
                        new() { Column = nombreCampo, Direction = "ASC" }
                    },
                    Limit = effectiveLimit,
                    DefaultAlias = defaultDbAlias
                };

                result = await _dapperCrudEngine.GetAllAsync<TerceroCampoAutocompleteOptionDto>(options);

                if (!result.Success)
                {
                    return new AppResponse<List<TerceroCampoAutocompleteOptionDto>>
                    {
                        Success = false,
                        Message = "Error consultando autocomplete de tercero",
                        ErrorMessage = result.ErrorMessage,
                        Data = new List<TerceroCampoAutocompleteOptionDto>(),
                        Meta = AppMetaBuilder.Build(result, 0, 0, nameof(SolicitaOpcionesAutocompleteCampoAsync), string.Empty)
                    };
                }

                var rows = (result.Data ?? Enumerable.Empty<TerceroCampoAutocompleteOptionDto>())
                    .Where(x => !string.IsNullOrWhiteSpace(x.TexValue))
                    .GroupBy(x => x.TexValue.Trim(), StringComparer.OrdinalIgnoreCase)
                    .Select(x => x.First())
                    .Take(effectiveLimit)
                    .ToList();

                return new AppResponse<List<TerceroCampoAutocompleteOptionDto>>
                {
                    Success = true,
                    Message = "YES",
                    Data = rows,
                    Meta = AppMetaBuilder.Build(result, rows.Count, 1, nameof(SolicitaOpcionesAutocompleteCampoAsync), string.Empty)
                };
            }
            catch (Exception ex)
            {
                return new AppResponse<List<TerceroCampoAutocompleteOptionDto>>
                {
                    Success = false,
                    Message = "Error consultando autocomplete de tercero",
                    ErrorMessage = ex.Message,
                    Data = new List<TerceroCampoAutocompleteOptionDto>(),
                    Meta = AppMetaBuilder.Build(result, 0, 0, nameof(SolicitaOpcionesAutocompleteCampoAsync), string.Empty)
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

        public async Task<AppResponse<bool>> EliminarRegistroAsync(
            string nombrePlantillaValidacion,
            string campoPrimaryKey,
            int idRegistro,
            string defaultDbAlias)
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

                var options = new QueryOptions
                {
                    TableName = nombrePlantillaValidacion,
                    DefaultAlias = defaultDbAlias,
                    Filters = new Dictionary<string, object>
                    {
                        { campoPrimaryKey, idRegistro }
                    }
                };

                result = await _dapperCrudEngine.DeleteAsync<object>(options);

                if (!result.Success)
                {
                    return new AppResponse<bool>
                    {
                        Success = false,
                        Message = result.Message,
                        ErrorMessage = result.ErrorMessage,
                        Data = false,
                        Meta = AppMetaBuilder.Build(result, 0, 0, nameof(EliminarRegistroAsync), string.Empty)
                    };
                }

                return new AppResponse<bool>
                {
                    Success = true,
                    Message = "YES",
                    Data = result.Data?.FirstOrDefault() ?? false,
                    Meta = AppMetaBuilder.Build(result, result.TotalRecords ?? 0, 1, nameof(EliminarRegistroAsync), string.Empty)
                };
            }
            catch (Exception ex)
            {
                return new AppResponse<bool>
                {
                    Success = false,
                    Message = "Error eliminando registro de tercero",
                    ErrorMessage = ex.Message,
                    Data = false,
                    Meta = AppMetaBuilder.Build(result, 0, 0, nameof(EliminarRegistroAsync), string.Empty)
                };
            }
        }

        public async Task<AppResponse<bool>> TieneGuiasEnvioAsync(
            int idRegistro,
            string defaultDbAlias)
        {
            var result = new QueryResult<object>();

            try
            {
                if (idRegistro <= 0)
                {
                    throw new ArgumentException("idRegistro debe ser mayor que cero.", nameof(idRegistro));
                }

                var options = new QueryOptions
                {
                    TableName = "ra_guia_interna",
                    Columns = new List<string> { "Destinatario_Ext" },
                    Filters = new Dictionary<string, object>
                    {
                        { "Destinatario_Ext", idRegistro }
                    },
                    Limit = 1,
                    DefaultAlias = defaultDbAlias
                };

                result = await _dapperCrudEngine.GetAllAsync<object>(options);

                if (!result.Success)
                {
                    return new AppResponse<bool>
                    {
                        Success = false,
                        Message = "Error verificando guias de envio del tercero",
                        ErrorMessage = result.ErrorMessage,
                        Data = false,
                        Meta = AppMetaBuilder.Build(result, 0, 0, nameof(TieneGuiasEnvioAsync), string.Empty)
                    };
                }

                return new AppResponse<bool>
                {
                    Success = true,
                    Message = "YES",
                    Data = result.Data?.Any() == true,
                    Meta = AppMetaBuilder.Build(result, result.Data?.Count() ?? 0, 1, nameof(TieneGuiasEnvioAsync), string.Empty)
                };
            }
            catch (Exception ex)
            {
                return new AppResponse<bool>
                {
                    Success = false,
                    Message = "Error verificando guias de envio del tercero",
                    ErrorMessage = ex.Message,
                    Data = false,
                    Meta = AppMetaBuilder.Build(result, 0, 0, nameof(TieneGuiasEnvioAsync), string.Empty)
                };
            }
        }

        public async Task<AppResponse<List<string>>> SolicitaPlantillasRadicacionConReferenciaAsync(
            int idScript,
            int idRegistro,
            string defaultDbAlias)
        {
            var resultPlantillas = new QueryResult<object>();

            try
            {
                if (idScript <= 0)
                {
                    throw new ArgumentException("idScript debe ser mayor que cero.", nameof(idScript));
                }

                if (idRegistro <= 0)
                {
                    throw new ArgumentException("idRegistro debe ser mayor que cero.", nameof(idRegistro));
                }

                var plantillasOptions = new QueryOptions
                {
                    TableName = "ra_script_actividades",
                    RawSelect = "DISTINCT NOMBRE_PLANTILLA AS NombrePlantilla",
                    Filters = new Dictionary<string, object>
                    {
                        { "Id_Script", idScript }
                    },
                    DefaultAlias = defaultDbAlias
                };

                resultPlantillas = await _dapperCrudEngine.GetAllAsync<object>(plantillasOptions);

                if (!resultPlantillas.Success)
                {
                    return new AppResponse<List<string>>
                    {
                        Success = false,
                        Message = "Error consultando plantillas de radicacion relacionadas al script",
                        ErrorMessage = resultPlantillas.ErrorMessage,
                        Data = new List<string>(),
                        Meta = AppMetaBuilder.Build(resultPlantillas, 0, 0, nameof(SolicitaPlantillasRadicacionConReferenciaAsync), string.Empty)
                    };
                }

                var plantillas = (resultPlantillas.Data ?? Enumerable.Empty<object>())
                    .Select(x => ReadString(x, "NombrePlantilla"))
                    .Where(x => !string.IsNullOrWhiteSpace(x))
                    .Distinct(StringComparer.OrdinalIgnoreCase)
                    .ToList();

                var relacionadas = new List<string>();
                foreach (var plantilla in plantillas)
                {
                    ValidateIdentifier(plantilla, nameof(plantilla));

                    var existenciaOptions = new QueryOptions
                    {
                        TableName = plantilla,
                        Columns = new List<string> { CampoTerceroExternoRadicacion },
                        Filters = new Dictionary<string, object>
                        {
                            { CampoTerceroExternoRadicacion, idRegistro }
                        },
                        Limit = 1,
                        DefaultAlias = defaultDbAlias
                    };

                    var existenciaResult = await _dapperCrudEngine.GetAllAsync<object>(existenciaOptions);
                    if (!existenciaResult.Success)
                    {
                        return new AppResponse<List<string>>
                        {
                            Success = false,
                            Message = "Error verificando referencias en plantillas de radicacion",
                            ErrorMessage = existenciaResult.ErrorMessage,
                            Data = relacionadas,
                            Meta = AppMetaBuilder.Build(existenciaResult, relacionadas.Count, 1, nameof(SolicitaPlantillasRadicacionConReferenciaAsync), string.Empty)
                        };
                    }

                    if (existenciaResult.Data?.Any() == true)
                    {
                        relacionadas.Add(plantilla);
                    }
                }

                return new AppResponse<List<string>>
                {
                    Success = true,
                    Message = "YES",
                    Data = relacionadas,
                    Meta = AppMetaBuilder.Build(resultPlantillas, relacionadas.Count, 1, nameof(SolicitaPlantillasRadicacionConReferenciaAsync), string.Empty)
                };
            }
            catch (Exception ex)
            {
                return new AppResponse<List<string>>
                {
                    Success = false,
                    Message = "Error verificando referencias en plantillas de radicacion",
                    ErrorMessage = ex.Message,
                    Data = new List<string>(),
                    Meta = AppMetaBuilder.Build(resultPlantillas, 0, 0, nameof(SolicitaPlantillasRadicacionConReferenciaAsync), string.Empty)
                };
            }
        }

        public async Task<AppResponse<bool>> ExisteRelacionValidacionRadicacionAsync(
            int idPlantillaValidacion,
            int idRegistro,
            string defaultDbAlias)
        {
            var result = new QueryResult<object>();

            try
            {
                if (idPlantillaValidacion <= 0)
                {
                    throw new ArgumentException("idPlantillaValidacion debe ser mayor que cero.", nameof(idPlantillaValidacion));
                }

                if (idRegistro <= 0)
                {
                    throw new ArgumentException("idRegistro debe ser mayor que cero.", nameof(idRegistro));
                }

                var options = new QueryOptions
                {
                    TableName = "ra_relacion_pla_validacion_pla_radicacion",
                    Columns = new List<string> { "id_relacion" },
                    Filters = new Dictionary<string, object>
                    {
                        { "id_plantilla_validacion", idPlantillaValidacion },
                        { "id_registro_plantilla_validacion", idRegistro }
                    },
                    Limit = 1,
                    DefaultAlias = defaultDbAlias
                };

                result = await _dapperCrudEngine.GetAllAsync<object>(options);

                if (!result.Success)
                {
                    return new AppResponse<bool>
                    {
                        Success = false,
                        Message = "Error verificando relacion validacion radicacion",
                        ErrorMessage = result.ErrorMessage,
                        Data = false,
                        Meta = AppMetaBuilder.Build(result, 0, 0, nameof(ExisteRelacionValidacionRadicacionAsync), string.Empty)
                    };
                }

                return new AppResponse<bool>
                {
                    Success = true,
                    Message = "YES",
                    Data = result.Data?.Any() == true,
                    Meta = AppMetaBuilder.Build(result, result.Data?.Count() ?? 0, 1, nameof(ExisteRelacionValidacionRadicacionAsync), string.Empty)
                };
            }
            catch (Exception ex)
            {
                return new AppResponse<bool>
                {
                    Success = false,
                    Message = "Error verificando relacion validacion radicacion",
                    ErrorMessage = ex.Message,
                    Data = false,
                    Meta = AppMetaBuilder.Build(result, 0, 0, nameof(ExisteRelacionValidacionRadicacionAsync), string.Empty)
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

        private static string EscapeLikePrefix(string value)
        {
            return value
                .Replace("\\", "\\\\")
                .Replace("%", "\\%")
                .Replace("_", "\\_");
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

        private static string ReadString(object row, string fieldName)
        {
            if (row is IReadOnlyDictionary<string, object?> readOnlyDictionary &&
                readOnlyDictionary.TryGetValue(fieldName, out var readOnlyValue))
            {
                return readOnlyValue?.ToString()?.Trim() ?? string.Empty;
            }

            if (row is IDictionary<string, object?> nullableDictionary &&
                nullableDictionary.TryGetValue(fieldName, out var nullableValue))
            {
                return nullableValue?.ToString()?.Trim() ?? string.Empty;
            }

            if (row is IDictionary<string, object> dictionary &&
                dictionary.TryGetValue(fieldName, out var value))
            {
                return value?.ToString()?.Trim() ?? string.Empty;
            }

            var property = row.GetType().GetProperty(fieldName);
            return property?.GetValue(row)?.ToString()?.Trim() ?? string.Empty;
        }
    }
}
