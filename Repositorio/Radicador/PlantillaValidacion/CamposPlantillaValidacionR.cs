
using MiApp.DTOs.DTOs.Radicacion.PlantillaValidacion;
using MiApp.Repository.DataAccess;
using MiApp.Repository.ErrorController;


namespace MiApp.Repository.Repositorio.Radicador.PlantillaValidacion
{
    public interface ICamposPlantillaValidacionR
    {
        Task<AppResponse<List<CAMPOS_PLANTILLA_VALIDACION_PQR>>> SolicitaCamposPlantillaValidacionPqr(
            int idScript,
            string defaultDbAlias
        );

        Task<AppResponse<string>> RetornaCampoPrimarykeyPlantillaValidacion(
            int idPlantillaValidacion,
            string defaultDbAlias
        );
    }

    public class CamposPlantillaValidacionR : ICamposPlantillaValidacionR
    {
        private readonly IDapperCrudEngine _DaperCrudEngine;

        public CamposPlantillaValidacionR(IDapperCrudEngine daperCrudEngine)
        {
            _DaperCrudEngine = daperCrudEngine;
        }

        public async Task<AppResponse<List<CAMPOS_PLANTILLA_VALIDACION_PQR>>> SolicitaCamposPlantillaValidacionPqr(
            int idScript,
            string defaultDbAlias
        )
        {
            var resultado = new QueryResult<CAMPOS_PLANTILLA_VALIDACION_PQR>();

            try
            {
                var queryOptions = new QueryOptions
                {
                    TableName = "relacion_script_plantilla rsp",
                    Columns = new List<string>
                    {
                        "cpv.Nombre_Campo",
                        "cpv.Tipo_Campo",
                        "cpv.Unico_campo_pqr AS Unico_campo",
                        "cpv.Aloja_null_campo_pqr AS Aloja_null_campo",
                        "cpv.Visible_Campo_pqr AS Visible_Campo",
                        "cpv.Obligatorio_Campo_pqr AS Obligatorio_Campo",
                        "cpv.Orden_Campos",
                        "cpv.Campo_Primari_Key as IDENTI_CAMPO",
                        "cpv.Campo_Iidenti_pqr",
                        "cpv.Campo_anualidad_pqr",
                        "cpv.Campo_nombre_pqr",
                        "cpv.Aleas_Campo_pqr",
                        "cpv.Campo_correo_electrnico_pqr",
                        "cpv.valida_capital_text",
                        "cpv.Campo_clasifcacion_identificacion_pqr",
                        "cpv.Campo_clasificacion_identificacion",
                        "cpv.Campo_clasificacion_poblacion_pqr",
                        "cpv.Campo_clasificacion_poblacion",
                        "cpv.Campo_clasificacion_sexo_pqr",
                        "cpv.Campo_clasificacion_sexo",
                        "cpv.tipo_iteractua_campo",
                        "cpv.tipo_agrupacion_campo"
                    },
                    Joins = new List<string>
                    {
                        @"INNER JOIN campos_plantilla_validacion cpv
                          ON cpv.Plantilla_Validacion_Id_Plantilla_Validacion =
                             rsp.Plantilla_Validacion_Id_Plantilla_Validacion"
                    },
                    Filters = new Dictionary<string, object>
                    {
                        { "rsp.script_actividades_id_script", idScript }
                    },
                    OrderByFields = new List<OrderByField>
                    {
                        new OrderByField { Column = "cpv.Orden_Campos", Direction = "ASC" }
                    },
                    DefaultAlias = defaultDbAlias
                };

                var resultadoD = await _DaperCrudEngine
                    .GetAllAsync<CAMPOS_PLANTILLA_VALIDACION_PQR>(queryOptions);

                if (resultadoD.Success && resultadoD.Data != null && resultadoD.Data.Any())
                {
                    return new AppResponse<List<CAMPOS_PLANTILLA_VALIDACION_PQR>>
                    {
                        Success = true,
                        Message = "YES",
                        Data = resultadoD.Data.ToList()
                    };
                }

                return new AppResponse<List<CAMPOS_PLANTILLA_VALIDACION_PQR>>
                {
                    Success = false,
                    Message = "No se encontraron campos validación",
                    ErrorMessage = resultadoD.Message,
                    Data = new List<CAMPOS_PLANTILLA_VALIDACION_PQR>(),
                    Meta = AppMetaBuilder.Build(
                        resultadoD,
                        0,
                        0,
                        "ValidacionR.SolicitaCamposPlantillaValidacionPqr",
                        ""
                    )
                };
            }
            catch (System.Exception ex)
            {
                return new AppResponse<List<CAMPOS_PLANTILLA_VALIDACION_PQR>>
                {
                    Success = false,
                    Message = "Error consultando campos validación",
                    ErrorMessage = ex.Message,
                    Data = null,
                    Meta = AppMetaBuilder.Build(
                        resultado,
                        0,
                        0,
                        "ValidacionR.SolicitaCamposPlantillaValidacionPqr",
                        ""
                    )
                };
            }
        }

        public async Task<AppResponse<string>> RetornaCampoPrimarykeyPlantillaValidacion(
            int idPlantillaValidacion,
            string defaultDbAlias
        )
        {
            var resultado = new QueryResult<string>();

            try
            {
                var queryOptions = new QueryOptions
                {
                    TableName = "campos_plantilla_validacion",
                    DefaultAlias = defaultDbAlias,
                    Limit = 1,
                    Columns = new List<string>
                    {
                        "Nombre_Campo"
                    },
                    Filters = new Dictionary<string, object>
                    {
                        { "plantilla_validacion_id_plantilla_validacion", idPlantillaValidacion },
                        { "Campo_Primari_key", 1 }
                    }
                };

                var resultadoD = await _DaperCrudEngine.GetAllAsync<string>(queryOptions);
                resultado = resultadoD;

                if (!resultado.Success)
                {
                    return new AppResponse<string>
                    {
                        Success = false,
                        Message = resultado.Message,
                        ErrorMessage = resultado.ErrorMessage,
                        Data = null
                    };
                }

                if (resultado.Data == null || !resultado.Data.Any())
                {
                    return new AppResponse<string>
                    {
                        Success = true,
                        Message = "NO_RECORD_FOUND",
                        ErrorMessage = "YES",
                        Data = null
                    };
                }

                var nombreCampo = resultado.Data.First();

                return new AppResponse<string>
                {
                    Success = true,
                    Message = "YES",
                    ErrorMessage = "YES",
                    Data = nombreCampo,
                    Meta = AppMetaBuilder.Build(
                        resultado,
                        1,
                        1,
                        "PlantillaValidacionR.RetornaCampoPrimarykeyPlantillaValidacion",
                        ""
                    )
                };
            }
            catch (System.Exception ex)
            {
                return new AppResponse<string>
                {
                    Success = false,
                    Message = "Error obteniendo campo primary key de plantilla de validación",
                    ErrorMessage = ex.Message,
                    Data = null,
                    Meta = AppMetaBuilder.Build(
                        resultado,
                        0,
                        0,
                        "PlantillaValidacionR.RetornaCampoPrimarykeyPlantillaValidacion",
                        ""
                    )
                };
            }
        }
    }
}

