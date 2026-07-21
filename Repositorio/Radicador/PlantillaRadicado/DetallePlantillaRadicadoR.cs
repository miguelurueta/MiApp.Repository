
using MiApp.DTOs.DTOs.Radicacion.PlatillaRadicado;
using MiApp.Models.Models.Radicacion.PlantillaRadicado;
using MiApp.Repository.DataAccess;
using MiApp.Repository.ErrorController;

namespace MiApp.Repository.Repositorio.Radicador.PlantillaRadicado
{
    public interface IDetallePlantillaRadicadoR
    {
        Task<AppResponse<CamposPlantillaDTO[]>> SolicitaCamposEspecializados(
            int IdPlantilla,
            string TipoPlantilla,
            string defaultDbAlias,
            int Estado_opcion_fecha,
            int Estado_opcion_cita_respuesta,
            int Estado_opcion_radicado_general);

        Task<AppResponse<string>> RetornaTipoCampoPlantillaRadicacion(
            int IdPlantillaRadicado,
            string nombreCampo,
            string defaultDbAlias);

        Task<AppResponse<DetallePlantillaRadicado>> RetornaDetalleCampoPlantillaRadicacion(
            int IdPlantillaRadicado,
            string nombreCampo,
            string defaultDbAlias);

        Task<AppResponse<DetallePlantillaRadicado[]>> SolicitaCamposDnamicos(
            int IdPlantillaRadicado,
            string defaultDbAlias);
    }
    public class DetallePlantillaRadicadoR : IDetallePlantillaRadicadoR
    {
        private readonly IDapperCrudEngine _DaperCrudEngine;

        public DetallePlantillaRadicadoR(IDapperCrudEngine daperCrudEngine)
        {
            _DaperCrudEngine = daperCrudEngine;
        }

        public async Task<AppResponse<CamposPlantillaDTO[]>> SolicitaCamposEspecializados(
            int IdPlantilla,
            string TipoPlantilla,
            string defaultDbAlias,
            int Estado_opcion_fecha,
            int Estado_opcion_cita_respuesta,
            int Estado_opcion_radicado_general)
        {
            var Resultado = new QueryResult<CamposPlantillaDTO>();

            try
            {
                string CampoDinamicoCargo =
                    (TipoPlantilla == "RADICACION ENTRANTE")
                    ? "CARGO_DESTINATARIO@CARGO_DESTINATARIO@VARCHAR@0@0@DIGITACION@CARGO_DESTINATARIO@100@CRDEST"
                    : "CARGO_REMITENTE@CARGO_REMITENTE@VARCHAR@0@0@DIGITACION@CARGO_REMITENTE@100@CREMIT";

                string[] Campos_estaticos =
                {
                    "Descripcion_Documento@RE_Descripcion_Documento@VARCHAR@1@1@SELECCION@TRAMITE DOCUMENTO@100@CLASIFIC",
                    "Anexos_Cor@RE_Anexos_Cor@VARCHAR@1@1@DIGITACION@ANEXOS@244@CRECEPCION",
                    "Fecha_Documento@RE_Fecha_Documento@DATE@0@0@DIGITACION@FECHA DOCUMENTO@20@CRECEPCION",
                    "Numero_Folios@RE_Numero_Folios@INT@1@1@DIGITACION@NUMERO FOLIOS@9@CLASIFIC",
                    "REMITENTE_COR@Remitente_Cor@VARCHAR@1@1@DIGITACION@REMITENTE@240@CREMIT",
                    "Destinatario_Cor@Destinatario_Cor@VARCHAR@1@1@SELECCION@DESTINATARIO@100@CRDEST",
                    "ASUNTO@ASUNTO@VARCHAR@0@1@DIGITACION@ASUNTO@240@CLASIFIC",
                    "TipoRadicado@TipoRadicado@VARCHAR@1@1@SELECCION@TIPO RADICACION@30@CRECEPCION",
                    CampoDinamicoCargo
                };

                var QueryOptionEmp = new QueryOptions
                {
                    TableName = "detalle_plantilla_radicado",
                    Filters = new Dictionary<string, object>
                    {
                        {"System_Plantilla_Radicado_id_Plantilla", IdPlantilla}
                    },
                    OrderByFields = new List<OrderByField>
                    {
                        new OrderByField{ Column = "System_Plantilla_Radicado_id_Plantilla", Direction = "DESC" }
                    },
                    DefaultAlias = defaultDbAlias
                };

                var ResultadoD = await _DaperCrudEngine.GetAllAsync<DetallePlantillaRadicado>(QueryOptionEmp);

                if (!ResultadoD.Success || ResultadoD.Data == null || !ResultadoD.Data.Any())
                {
                    return new AppResponse<CamposPlantillaDTO[]>
                    {
                        Success = false,
                        Message = "Error solicitando campos especializados " + ResultadoD.Message,
                        ErrorMessage = ResultadoD.ErrorMessage,
                        Data = null,
                        Meta = AppMetaBuilder.Build(Resultado, 1, 1,
                               "DetallePlantillaRadicado.SolicitaCamposEspecializados", "")
                    };
                }

                List<CamposPlantillaDTO> CamposPlantilla = new List<CamposPlantillaDTO>();
                int Iconta = 0;

                // CAMPOS ESTÁTICOS
                foreach (var item in Campos_estaticos)
                {
                    var arr = item.Split('@');

                    CamposPlantilla.Add(new CamposPlantillaDTO
                    {
                        System_Plantilla_Radicado_id_Plantilla = IdPlantilla,
                        Campo_Plantilla = arr[0],
                        ID_CAMPO_ASPNET = arr[1],
                        Tipo_Campo = arr[2],
                        Campo_Obligatorio = int.Parse(arr[3]),
                        Estado_Campo = int.Parse(arr[4]),
                        Comportamiento_Campo = arr[5],
                        Alias_Campo = arr[6],
                        tam_campo = int.Parse(arr[7]),
                        Orden_Campo = Iconta,
                        campo_sistema = 1,
                        estado_dinamico_estatico = 1,
                        Campo_rad_externo = 1,
                        Campo_rad_interno = 1,
                        Campo_rad_simple = 1,
                        Descripcion_Campo = "",
                        TagSesion = arr[8],
                        disable_campo = 0
                    });

                    Iconta++;
                }

                // CAMPOS DINÁMICOS BD
                foreach (var row in ResultadoD.Data)
                {
                    var item = new CamposPlantillaDTO
                    {
                        System_Plantilla_Radicado_id_Plantilla = row.System_Plantilla_Radicado_id_Plantilla,
                        Campo_Plantilla = row.Campo_Plantilla ?? "",
                        Tipo_Campo = row.Tipo_Campo,
                        Comportamiento_Campo = row.Comportamiento_Campo,
                        Alias_Campo = row.Alias_Campo,
                        Orden_Campo = row.Orden_Campo == 0 ? 10000 : row.Orden_Campo,
                        Estado_Campo = (int)row.Estado_Campo,
                        Descripcion_Campo = row.Descripcion_Campo,
                        Campo_Obligatorio = row.Campo_Obligatorio,
                        Campo_rad_interno = row.Campo_rad_interno,
                        Campo_rad_externo = row.Campo_rad_externo,
                        Campo_rad_simple = row.Campo_rad_simple,
                        tam_campo = row.tam_campo,
                        estado_dinamico_estatico = 2,
                        TagSesion = row.TagSesion,
                        campo_sistema = 0,
                        disable_campo = 0
                    };

                    switch (item.Campo_Plantilla)
                    {
                        case "CITARADICADO":
                            item.Estado_Campo = Estado_opcion_cita_respuesta;
                            item.campo_sistema = 1;
                            break;

                        case "FECHALIMITERESPUESTA":
                            item.Estado_Campo = Estado_opcion_fecha;
                            item.campo_sistema = 1;
                            break;
                    }

                    CamposPlantilla.Add(item);
                    Iconta++;
                }

                return new AppResponse<CamposPlantillaDTO[]>
                {
                    Success = true,
                    Message = "OK",
                    Data = CamposPlantilla.ToArray(),
                    Meta = AppMetaBuilder.Build(Resultado,
                        CamposPlantilla.Count,
                        CamposPlantilla.Count,
                        "DetallePlantillaRadicado.SolicitaCamposEspecializados", "")
                };
            }
            catch (Exception ex)
            {
                return new AppResponse<CamposPlantillaDTO[]>
                {
                    Success = false,
                    Message = "Error solicitando estructura.",
                    ErrorMessage = ex.Message,
                    Data = null,
                    Meta = AppMetaBuilder.Build(Resultado, 1, 1,
                           "DetallePlantillaRadicado.SolicitaCamposEspecializados", "")
                };
            }
        }

        public async Task<AppResponse<string>> RetornaTipoCampoPlantillaRadicacion(
            int IdPlantillaRadicado,
            string NombreCampo,
            string defaultDbAlias)
        {
            try
            {
                var options = new QueryOptions
                {
                    TableName = "detalle_plantilla_radicado",
                    Columns = new List<string> { "tipo_campo" },
                    Filters = new Dictionary<string, object>
                    {
                        {"System_Plantilla_Radicado_id_Plantilla", IdPlantillaRadicado},
                        {"Campo_Plantilla", NombreCampo}
                    },
                    Limit = 1,
                    DefaultAlias = defaultDbAlias
                };

                QueryResult<string> resultado =
                    await _DaperCrudEngine.GetAllAsync<string>(options);

                if (resultado.Data == null || !resultado.Data.Any())
                {
                    return new AppResponse<string>
                    {
                        Success = true,
                        Message = "NO_RECORD_FOUND",
                        Data = null
                    };
                }

                return new AppResponse<string>
                {
                    Success = true,
                    Message = "YES",
                    Data = resultado.Data.First()
                };
            }
            catch (Exception ex)
            {
                return new AppResponse<string>
                {
                    Success = false,
                    Message = "ERROR",
                    ErrorMessage = ex.Message,
                    Data = null,
                    Meta = null
                };
            }
        }

        public async Task<AppResponse<DetallePlantillaRadicado>> RetornaDetalleCampoPlantillaRadicacion(
            int IdPlantillaRadicado,
            string NombreCampo,
            string defaultDbAlias)
        {
            try
            {
                var options = new QueryOptions
                {
                    TableName = "detalle_plantilla_radicado",
                    Filters = new Dictionary<string, object>
                    {
                        {"System_Plantilla_Radicado_id_Plantilla", IdPlantillaRadicado},
                        {"Campo_Plantilla", NombreCampo}
                    },
                    Limit = 1,
                    DefaultAlias = defaultDbAlias
                };

                var resultado = await _DaperCrudEngine.GetAllAsync<DetallePlantillaRadicado>(options);

                if (!resultado.Success)
                {
                    return new AppResponse<DetallePlantillaRadicado>
                    {
                        Success = false,
                        Message = "Error consultando detalle de campo destino",
                        ErrorMessage = resultado.ErrorMessage,
                        Data = null
                    };
                }

                if (resultado.Data == null || !resultado.Data.Any())
                {
                    return new AppResponse<DetallePlantillaRadicado>
                    {
                        Success = true,
                        Message = "NO_RECORD_FOUND",
                        Data = null
                    };
                }

                return new AppResponse<DetallePlantillaRadicado>
                {
                    Success = true,
                    Message = "YES",
                    Data = resultado.Data.First()
                };
            }
            catch (Exception ex)
            {
                return new AppResponse<DetallePlantillaRadicado>
                {
                    Success = false,
                    Message = "Error consultando detalle de campo destino",
                    ErrorMessage = ex.Message,
                    Data = null
                };
            }
        }

        public async Task<AppResponse<DetallePlantillaRadicado[]>> SolicitaCamposDnamicos(
            int IdPlantillaRadicado,
            string defaultDbAlias)
        {
            try
            {
                var options = new QueryOptions
                {
                    TableName = "detalle_plantilla_radicado",
                    Filters = new Dictionary<string, object>
                    {
                        {"System_Plantilla_Radicado_id_Plantilla", IdPlantillaRadicado}
                    },
                    OrderByFields = new List<OrderByField>
                    {
                        new OrderByField { Column = "Orden_Campo", Direction = "ASC" }
                    },
                    DefaultAlias = defaultDbAlias
                };

                var result = await _DaperCrudEngine.GetAllAsync<DetallePlantillaRadicado>(options);
                if (!result.Success)
                {
                    return new AppResponse<DetallePlantillaRadicado[]>
                    {
                        Success = false,
                        Message = "Error consultando campos dinamicos",
                        ErrorMessage = result.ErrorMessage ?? result.Message,
                        Data = null
                    };
                }

                return new AppResponse<DetallePlantillaRadicado[]>
                {
                    Success = true,
                    Message = "OK",
                    Data = result.Data?.ToArray() ?? []
                };
            }
            catch (Exception ex)
            {
                return new AppResponse<DetallePlantillaRadicado[]>
                {
                    Success = false,
                    Message = "Error consultando campos dinamicos",
                    ErrorMessage = ex.Message,
                    Data = null
                };
            }
        }
    }
}


