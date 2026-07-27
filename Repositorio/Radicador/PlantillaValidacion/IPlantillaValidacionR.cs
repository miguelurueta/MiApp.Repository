
using MiApp.DTOs.DTOs.General;
using MiApp.DTOs.DTOs.Radicacion.PlatillaRadicado;
using MiApp.Models.Models.Radicacion.PlantillaValidacion;
using MiApp.Repository.DataAccess;
using MiApp.Repository.ErrorController;

namespace MiApp.Repository.Repositorio.Radicador.PlantillaValidacion
{
    // ============================
    // INTERFAZ
    // ============================
    public interface IPlantillaValidacionR
    {
        Task<AppResponse<string>> SolicitaNombrePlantillaValidacion(int IdScriptValidacion, string defaultDbAlias);

        Task<AppResponse<TipoValidacionCampoResult>> AsignaTipoValidacionCampos(
    CamposPlantillaDTO[] stru,
    string nombreCampo);

        Task<AppResponse<List<rowTomSelect>>>
        SolicitaDatosAutoCompleteTerceroPlantilla(Class_config_general_service configService, string valueAuto, string defaultDbAlias);

        Task<AppResponse<Plantillavalidacion>>
            SolicitaEstructuraPlantillaValidacion(int idPlantilla, string defaultAlias);

        Task<AppResponse<List<object>>>
            SolictaDatosFuenteDestinoPlantillaValidacionRemitennte(
                int IdRegistro,
                string NombrePlantillaValidacion,
                string NombreCampoPrinary,
                List<RelCamposValRadic> RelCamposValRadic,
                string defaultDbAlias
            );

        Task<AppResponse<List<RelCamposValRadic>>> SolicitaRelacionCamposValidacionDinamica(
            int idScript,
            string defaultDbAlias);
    }

    // ============================
    // IMPLEMENTACIÓN
    // ============================
    public class PlantillaValidacionR : IPlantillaValidacionR
    {
        private readonly IDapperCrudEngine _DaperCrudEngine;

        public PlantillaValidacionR(IDapperCrudEngine daperCrudEngine)
        {
            _DaperCrudEngine = daperCrudEngine;
        }

        // =========================================================
        // 1. Solicita estructura plantilla validación
        // =========================================================
        public async Task<AppResponse<Plantillavalidacion>> SolicitaEstructuraPlantillaValidacion(
            int idPlantilla,
            string defaultAlias)
        {
            try
            {
                var opciones = new QueryOptions
                {
                    TableName = "plantilla_validacion",
                    Filters = new Dictionary<string, object>
                    {
                        { "Id_Plantilla_Validacion", idPlantilla }
                    },
                    Limit = 1,
                    DefaultAlias = defaultAlias
                };

                var resultado = await _DaperCrudEngine.GetAllAsync<Plantillavalidacion>(opciones);

                if (resultado.Data == null || !resultado.Data.Any())
                {
                    return new AppResponse<Plantillavalidacion>
                    {
                        Success = false,
                        Message = "NO_RECORD_FOUND",
                        Data = null
                    };
                }

                return new AppResponse<Plantillavalidacion>
                {
                    Success = true,
                    Message = "YES",
                    Data = resultado.Data.First()
                };
            }
            catch (Exception ex)
            {
                return new AppResponse<Plantillavalidacion>
                {
                    Success = false,
                    Message = "Error al obtener la estructura de la plantilla de validación",
                    ErrorMessage = ex.Message,
                    Data = null
                };
            }
        }

        // =========================================================
        // 2. Asigna tipo validación a campos
        // =========================================================
        public async Task<AppResponse<TipoValidacionCampoResult>> AsignaTipoValidacionCampos(
                                                                    CamposPlantillaDTO[] stru,
                                                                    string nombreCampo)
        {
            var resultado = new QueryResult<TipoValidacionCampoResult>();

            try
            {
                if (stru == null || stru.Length == 0)
                {
                    return new AppResponse<TipoValidacionCampoResult>
                    {
                        Success = false,
                        Message = "Sin datos de estructura",
                        Data = null,
                        Meta = AppMetaBuilder.Build(resultado, 0, 0,
                            "TipoValidacionR.AsignaTipoValidacionCampos", "")
                    };
                }

                var campo = stru.FirstOrDefault(x =>
                    string.Equals(x.Campo_Plantilla, nombreCampo, StringComparison.OrdinalIgnoreCase));

                if (campo == null)
                {
                    return new AppResponse<TipoValidacionCampoResult>
                    {
                        Success = false,
                        Message = "Campo no encontrado",
                        Data = null,
                        Meta = AppMetaBuilder.Build(resultado, 0, 0,
                            "TipoValidacionR.AsignaTipoValidacionCampos", "")
                    };
                }

                var dto = new TipoValidacionCampoResult
                {
                    TipoScript = campo.TIPO_SCRIPT,
                    IdSCript = campo.ID_SCRIPT
                };

                resultado.Data = new List<TipoValidacionCampoResult> { dto };

                return new AppResponse<TipoValidacionCampoResult>
                {
                    Success = true,
                    Message = "OK",
                    Data = dto,
                    Meta = AppMetaBuilder.Build(resultado, 1, 1,
                        "TipoValidacionR.AsignaTipoValidacionCampos", "")
                };
            }
            catch (Exception ex)
            {
                return new AppResponse<TipoValidacionCampoResult>
                {
                    Success = false,
                    Message = "Error obteniendo tipo de validación",
                    ErrorMessage = ex.Message,
                    Data = null,
                    Meta = AppMetaBuilder.Build(resultado, 0, 0,
                        "TipoValidacionR.AsignaTipoValidacionCampos", "")
                };
            }
        }

        
        // =========================================================
        // 3. Solicita nombre plantilla validación
        // =========================================================
        public async Task<AppResponse<string>> SolicitaNombrePlantillaValidacion(
            int IdScriptValidacion,
            string defaultDbAlias)
        {
            var resultado = new QueryResult<string>();

            try
            {
                var options = new QueryOptions
                {
                    TableName = "relacion_script_plantilla rsp",
                    Columns = new List<string> { "pv.Nombre_Plantilla" },
                    Joins = new List<string>
                    {
                        "INNER JOIN PLANTILLA_VALIDACION pv " +
                        "ON pv.Id_Plantilla_Validacion = rsp.Plantilla_Validacion_Id_Plantilla_Validacion"
                    },
                    Filters = new Dictionary<string, object>
                    {
                        { "rsp.script_actividades_id_script", IdScriptValidacion }
                    },
                    Limit = 1,
                    DefaultAlias = defaultDbAlias
                };

                var resultadoD = await _DaperCrudEngine.GetAllAsync<string>(options);

                if (resultadoD.Success && resultadoD.Data.Any())
                {
                    return new AppResponse<string>
                    {
                        Success = true,
                        Message = "YES",
                        Data = resultadoD.Data.First(),
                        Meta = AppMetaBuilder.Build(resultadoD, 1, 1,
                            "ValidacionR.SolicitaNombrePlantillaValidacion", "")
                    };
                }

                return new AppResponse<string>
                {
                    Success = false,
                    Message = "Imposible encontrar el nombre de la plantilla validación",
                    ErrorMessage = resultadoD.Message,
                    Data = null
                };
            }
            catch (Exception ex)
            {
                return new AppResponse<string>
                {
                    Success = false,
                    Message = "Error consultando nombre plantilla validación",
                    ErrorMessage = ex.Message,
                    Data = null
                };
            }
        }

        // =========================================================
        // 4. Autocomplete terceros (TomSelect MultiColumn)
        // =========================================================
        public async Task<AppResponse<List<rowTomSelect>>>
           SolicitaDatosAutoCompleteTerceroPlantilla(Class_config_general_service configService,
            string valueAuto,
            string defaultDbAlias)
        {
            try
            {
                
                var parameterTomSelelect = configService.TomPParameterTomSelelect;
                if (parameterTomSelelect == null)
                {
                    return new AppResponse<List<rowTomSelect>>
                    {
                        Success = false,
                        Message = "El parámetro TomPParameterTomSelelect no está inicializado",
                        Data = null
                    };
                }

                if (string.IsNullOrWhiteSpace(valueAuto))
                {
                    configService.Item_Tom_row = new List<rowTomSelect>
                {
                new rowTomSelect
                {
                    idValue = -1,
                    texValue = "No resultados"
                }
                };

                    return new AppResponse<List<rowTomSelect>>
                    {
                        Success = true,
                        Message = "NO_VALUE",
                        Data = null
                    };
                }

                if (string.IsNullOrWhiteSpace(parameterTomSelelect.NameCampoPrimary))
                {
                    return new AppResponse<List<rowTomSelect>>
                    {
                        Success = false,
                        Message = "ERROR_CONFIG",
                        ErrorMessage = "El campo primary key del autocomplete no esta configurado.",
                        Data = null
                    };
                }

                var columnas = parameterTomSelelect.CamposTomList
                    .Select(c => c.NombreCampoTomList)
                    .Where(x => !string.IsNullOrWhiteSpace(x))
                    .Select(x => x.Trim())
                    .Distinct(StringComparer.OrdinalIgnoreCase)
                    .ToList();

                if (!columnas.Contains(parameterTomSelelect.NameCampoPrimary, StringComparer.OrdinalIgnoreCase))
                    columnas.Insert(0, parameterTomSelelect.NameCampoPrimary.Trim());

                var filtros = parameterTomSelelect.CamposTomSelect
                    .Where(x => !string.IsNullOrWhiteSpace(x.NombreCampoTomSlect))
                    .ToDictionary(x => x.NombreCampoTomSlect, x => (object)valueAuto);

                var options = new QueryOptions
                {
                    TableName = parameterTomSelelect.NombrePlantillaValidacion,
                    Columns = columnas,
                    Filters = filtros,
                    UseLikeOperator = true,
                    UseOrOperator = true,
                    Limit = 50,
                    DefaultAlias = defaultDbAlias
                };

                var resultado = await _DaperCrudEngine.GetAllAsync<object>(options);

                if (!resultado.Success || resultado.Data == null)
                {
                    return new AppResponse<List<rowTomSelect>>
                    {
                        Success = false,
                        Message = "ERROR_QUERY",
                        ErrorMessage = resultado.ErrorMessage,
                        Data = null
                    };
                }

                var lista = new List<rowTomSelect>();
                const string sep = " | ";

                foreach (IDictionary<string, object> row in resultado.Data)
                {
                    int idVal_ = row.ContainsKey(parameterTomSelelect.NameCampoPrimary)
                                 && row[parameterTomSelelect.NameCampoPrimary] != null
                                 && int.TryParse(row[parameterTomSelelect.NameCampoPrimary].ToString(), out var parsed)
                                 ? parsed
                                 : 0;

                    var textParts = new List<string>();
                    foreach (var campo in parameterTomSelelect.CamposTomList)
                    {
                        if (row.ContainsKey(campo.NombreCampoTomList) && row[campo.NombreCampoTomList] != null)
                        {
                            textParts.Add(
                                row[campo.NombreCampoTomList] is DateTime dt
                                    ? dt.ToString("yyyy-MM-dd")
                                    : row[campo.NombreCampoTomList].ToString()
                            );
                        }
                    }

                    lista.Add(new rowTomSelect
                    {
                        idValue = idVal_,
                        texValue = string.Join(sep, textParts)
                    });
                }
                configService.Item_Tom_row = lista;
                return new AppResponse<List<rowTomSelect>>
                {
                    Success = true,
                    Message = "YES",
                    Data = lista,
                    Meta = AppMetaBuilder.Build(resultado, lista.Count, lista.Count,
                        "AutoCompleteR.SolicitaDatosAutoCompleteTerceroPlantilla", "")
                };
            }
            catch (Exception ex)
            {
                return new AppResponse<List<rowTomSelect>>
                {
                    Success = false,
                    Message = "Error obteniendo datos de autocompletado",
                    ErrorMessage = ex.Message,
                    Data = null
                };
            }
        }
        // =========================================================
        // 5. Fuente → Destino plantilla validación
        // =========================================================
        public async Task<AppResponse<List<object>>> SolictaDatosFuenteDestinoPlantillaValidacionRemitennte(
            int IdRegistro,
            string NombrePlantillaValidacion,
            string NombreCampoPrinary,
            List<RelCamposValRadic> RelCamposValRadic,
            string defaultDbAlias)
        {
            var resultado = new QueryResult<object>();

            try
            {
                var opciones = new QueryOptions
                {
                    TableName = NombrePlantillaValidacion,
                    Columns = RelCamposValRadic.Select(x => x.Campo_Fuente_Plan_Valid).ToList(),
                    Filters = new Dictionary<string, object>
                    {
                        { NombreCampoPrinary, IdRegistro }
                    },
                    DefaultAlias = defaultDbAlias
                };

                resultado = await _DaperCrudEngine.GetAllAsync<object>(opciones);

                if (resultado.Success && resultado.Data.Any())
                {
                    return new AppResponse<List<object>>
                    {
                        Success = true,
                        Message = "YES",
                        Data = resultado.Data.ToList(),
                        Meta = AppMetaBuilder.Build(resultado, 1, 1,
                            "ValidacionR.SolictaDatosFuenteDestinoPlantillaValidacionRemitennte", "")
                    };
                }

                return new AppResponse<List<object>>
                {
                    Success = false,
                    Message = "Imposible encontrar datos para la plantilla de validación",
                    ErrorMessage = resultado.Message,
                    Data = null
                };
            }
            catch (Exception ex)
            {
                return new AppResponse<List<object>>
                {
                    Success = false,
                    Message = "Error consultando plantilla de validación",
                    ErrorMessage = ex.Message,
                    Data = null
                };
            }
        }

        public async Task<AppResponse<List<RelCamposValRadic>>> SolicitaRelacionCamposValidacionDinamica(
            int idScript,
            string defaultDbAlias)
        {
            var resultado = new QueryResult<RelCamposValRadic>();

            try
            {
                var opciones = new QueryOptions
                {
                    TableName = "rel_campos_val_radic",
                    Filters = new Dictionary<string, object>
                    {
                        { "Script_actividades_Id_Script", idScript }
                    },
                    DefaultAlias = defaultDbAlias
                };

                resultado = await _DaperCrudEngine.GetAllAsync<RelCamposValRadic>(opciones);

                if (!resultado.Success)
                {
                    return new AppResponse<List<RelCamposValRadic>>
                    {
                        Success = false,
                        Message = "Error consultando relacion fuente destino",
                        ErrorMessage = resultado.ErrorMessage,
                        Data = null
                    };
                }

                return new AppResponse<List<RelCamposValRadic>>
                {
                    Success = true,
                    Message = "YES",
                    Data = resultado.Data?.ToList() ?? new List<RelCamposValRadic>(),
                    Meta = AppMetaBuilder.Build(resultado, resultado.Data?.Count() ?? 0, 1,
                        "ValidacionR.SolicitaRelacionCamposValidacionDinamica", "")
                };
            }
            catch (Exception ex)
            {
                return new AppResponse<List<RelCamposValRadic>>
                {
                    Success = false,
                    Message = "Error consultando relacion fuente destino",
                    ErrorMessage = ex.Message,
                    Data = null
                };
            }
        }
    }
}
