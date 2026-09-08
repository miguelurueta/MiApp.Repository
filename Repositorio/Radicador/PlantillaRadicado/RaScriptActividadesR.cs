
using MiApp.DTOs.DTOs.Radicacion.PlantillaValidacion;
using MiApp.Models.Models.Radicacion.PlantillaRadicado;
using MiApp.Repository.DataAccess;
using MiApp.Repository.ErrorController;


namespace MiApp.Repository.Repositorio.Radicador.PlantillaRadicado
{
    public interface IRaScriptActividadesR
    {
        Task<AppResponse<List<validacion_plantilla>>>
            ListaCamposValidacionPlantilla(int id_plantilla, string defaultDbAlias);

        Task<AppResponse<RaScriptActividades>>
            SolicitaEstructuraScripValidacion(int IdScript, string defaultDbAlias);
    }
    public class RaScriptActividadesR : IRaScriptActividadesR
    {
        private readonly IDapperCrudEngine _DaperCrudEngine;

        public RaScriptActividadesR(IDapperCrudEngine daperCrudEngine)
        {
            _DaperCrudEngine = daperCrudEngine;
        }

        /// <summary>
        /// Solicita estructura de campos de validación por plantilla de radicación
        /// Ing. Miguel Angel Urueta Miranda
        /// Fecha: 2025-11-05
        /// </summary>
        public async Task<AppResponse<List<validacion_plantilla>>>
     ListaCamposValidacionPlantilla(int id_plantilla, string defaultDbAlias)
        {
            try
            {
                var queryOptions = new QueryOptions
                {
                    TableName = "ra_script_actividades",
                    Filters = new Dictionary<string, object>
            {
                { "system_plantilla_radicado_id_Plantilla", id_plantilla },
                { "Estado_Script", 1 }
            },
                    OrderByFields = new List<OrderByField>
            {
                new OrderByField { Column = "Id_Script", Direction = "ASC" }
            },
                    DefaultAlias = defaultDbAlias
                };

                var result = await _DaperCrudEngine.GetAllAsync<RaScriptActividades>(queryOptions);

                // ---------- ERROR CONSULTA ----------
                if (!result.Success)
                {
                    return new AppResponse<List<validacion_plantilla>>
                    {
                        Success = false,
                        Message = "Error consultando scripts de validación",
                        ErrorMessage = result.ErrorMessage,
                        Data = null,
                        Meta = AppMetaBuilder.Build(result, 0, 0, nameof(ListaCamposValidacionPlantilla), "")
                    };
                }

                // ---------- SIN DATOS ----------
                if (result.Data == null || !result.Data.Any())
                {
                    return new AppResponse<List<validacion_plantilla>>
                    {
                        Success = true,
                        Message = result.Message ?? "SIN RESULTADOS",
                        Data = new List<validacion_plantilla>(),
                        Meta = AppMetaBuilder.Build(result, 0, 0, nameof(ListaCamposValidacionPlantilla), "")
                    };
                }

                // ---------- MAPEO ----------
                var listaFinal = result.Data.Select(row => new validacion_plantilla
                {
                    Campo_Plantilla = row.NOMBRE_CAMPO ?? string.Empty,
                    TIPO_SCRIPT = row.TIPO_SCRIPT ?? string.Empty,
                    COMBINACION_TECLA = row.COMBINACION_TECLA ?? string.Empty,
                    VALOR_SCRIPT = row.Valor_Script ?? string.Empty,
                    ESTADO_ESCRIPT = row.Estado_Script,
                    PLATAFORMA_SCRIPT = row.PLATAFORMA_SCRIPT ?? string.Empty,
                    ID_SCRIPT = row.Id_Script
                }).ToList();

                return new AppResponse<List<validacion_plantilla>>
                {
                    Success = true,
                    Message = "YES",
                    Data = listaFinal,
                    Meta = AppMetaBuilder.Build(result, 0, 0, nameof(ListaCamposValidacionPlantilla), "")
                };
            }
            catch (Exception ex)
            {
                return new AppResponse<List<validacion_plantilla>>
                {
                    Success = false,
                    Message = "Error en ListaCamposValidacionPlantilla",
                    ErrorMessage = ex.Message,
                    Data = null,
                    Meta = new AppMeta
                    {
                        Debug = new AppDebug
                        {
                            StackTrace = ex.StackTrace ?? "",
                            ExceptionType = ex.GetType().Name
                        }
                    }
                };
            }
        }


        //public async Task<AppResponse<List<validacion_plantilla>>>
        //    ListaCamposValidacionPlantilla(int id_plantilla, string defaultDbAlias)
        //{
        //    try
        //    {
        //        var queryOptions = new QueryOptions
        //        {
        //            TableName = "ra_script_actividades",
        //            Filters = new Dictionary<string, object>
        //            {
        //                { "system_plantilla_radicado_id_Plantilla", id_plantilla },
        //                { "Estado_Script", 1 }
        //            },
        //            OrderByFields = new List<OrderByField>
        //            {
        //                new OrderByField { Column = "Id_Script", Direction = "ASC" }
        //            },
        //            DefaultAlias = defaultDbAlias
        //        };

        //        var result = await _DaperCrudEngine.GetAllAsync<RaScriptActividades>(queryOptions);

        //        if (!result.Success)
        //        {
        //            return new AppResponse<List<validacion_plantilla>>
        //            {
        //                Success = false,
        //                Message = "Error consultando scripts de validación",
        //                ErrorMessage = result.ErrorMessage,
        //                Data = null,
        //                Meta = null
        //            };
        //        }

        //        if (result.Data == null || result.Data.Any())
        //        {
        //            return new AppResponse<List<validacion_plantilla>>
        //            {
        //                Success = false,
        //                Message = result.Message,
        //                Data = null,
        //                Meta = null
        //            };
        //        }

        //        var listaFinal = new List<validacion_plantilla>();
        //        foreach (var row in result.Data)
        //        {
        //            listaFinal.Add(new validacion_plantilla
        //            {
        //                Campo_Plantilla = row.NOMBRE_CAMPO ?? string.Empty,
        //                TIPO_SCRIPT = row.TIPO_SCRIPT ?? string.Empty,
        //                COMBINACION_TECLA = row.COMBINACION_TECLA ?? string.Empty,
        //                VALOR_SCRIPT = row.Valor_Script ?? string.Empty,
        //                ESTADO_ESCRIPT = row.Estado_Script,
        //                PLATAFORMA_SCRIPT = row.PLATAFORMA_SCRIPT ?? string.Empty,
        //                ID_SCRIPT = row.Id_Script
        //            });
        //        }
        //        return new AppResponse<List<validacion_plantilla>>
        //        {
        //            Success = true,
        //            Message = "YES",
        //            Data = listaFinal
        //        };
        //    }
        //    catch (Exception ex)
        //    {
        //        return new AppResponse<List<validacion_plantilla>>
        //        {
        //            Success = false,
        //            Message = "Error en ListaCamposValidacionPlantilla",
        //            ErrorMessage = ex.Message,
        //            Data = null,
        //            Meta = null
        //        };
        //    }
        //}

        public async Task<AppResponse<RaScriptActividades>>
            SolicitaEstructuraScripValidacion(int IdScript, string defaultDbAlias)
        {
            try
            {
                var queryOptions = new QueryOptions
                {
                    TableName = "ra_script_actividades",
                    Filters = new Dictionary<string, object>
                    {
                        { "Id_Script", IdScript },
                        { "Estado_Script", 1 }
                    },
                    OrderByFields = new List<OrderByField>
                    {
                        new OrderByField { Column = "Id_Script", Direction = "ASC" }
                    },
                    DefaultAlias = defaultDbAlias
                };

                var result = await _DaperCrudEngine.GetAllAsync<RaScriptActividades>(queryOptions);

                if (!result.Success)
                {
                    return new AppResponse<RaScriptActividades>
                    {
                        Success = false,
                        Message = "Error consultando scripts de validación",
                        ErrorMessage = result.ErrorMessage,
                        Data = null,
                        Meta = null
                    };
                }

                if (result.Data == null || !result.Data.Any())
                {
                    return new AppResponse<RaScriptActividades>
                    {
                        Success = true,
                        Message = "NO_RECORD_FOUND",
                        Data = null,
                        Meta = null
                    };
                }

                return new AppResponse<RaScriptActividades>
                {
                    Success = true,
                    Message = "YES",
                    Data = result.Data.First()
                };
            }
            catch (Exception ex)
            {
                return new AppResponse<RaScriptActividades>
                {
                    Success = false,
                    Message = "Error en SolicitaEstructuraValidacion",
                    ErrorMessage = ex.Message,
                    Data = null,
                    Meta = null
                };
            }
        }
    }
}

