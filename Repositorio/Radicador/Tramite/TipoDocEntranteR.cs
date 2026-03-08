
using MiApp.DTOs.DTOs.General;
using MiApp.DTOs.DTOs.Errors;
using MiApp.DTOs.DTOs.Utilidades;
using MiApp.Models.Models.Radicacion.TipoTramite;
using MiApp.Repository.DataAccess;
using MiApp.Repository.ErrorController;


namespace MiApp.Repository.Repositorio.Radicador.Tramite
{
    public interface ITipoDocEntranteR
    {
        Task<AppResponses<TipoDocEntrante>> SolicitaEstructuraTipoDoEntrante(
            int idTipoDocEntrante,
            string defaultDbAlias);
        Task<AppResponse<List<serviceIlistdrow>>>
            SolicitaListaTipoTramite(
                int idPlantilla,
                int utilTipoSimple,
                int utilTipo,
                string defaultDbAlias
            );
    }

    public class TipoDocEntranteR : ITipoDocEntranteR
    {
        private readonly IDapperCrudEngine _DaperCrudEngine;

        public TipoDocEntranteR(IDapperCrudEngine daperCrudEngine)
        {
            _DaperCrudEngine = daperCrudEngine;
        }

        public async Task<AppResponses<TipoDocEntrante>> SolicitaEstructuraTipoDoEntrante(
            int idTipoDocEntrante,
            string defaultDbAlias)
        {
            try
            {
                var queryOptions = new QueryOptions
                {
                    TableName = "tipo_doc_entrante",
                    Filters = new Dictionary<string, object>
                    {
                        { "id_Tipo_Doc_Entrante", idTipoDocEntrante }
                    },
                    Limit = 1,
                    DefaultAlias = defaultDbAlias
                };

                var queryResult = await _DaperCrudEngine.GetAllAsync<TipoDocEntrante>(queryOptions);
                if (queryResult.Success && queryResult.Data != null && queryResult.Data.Any())
                {
                    return new AppResponses<TipoDocEntrante>
                    {
                        success = true,
                        message = "YES",
                        data = queryResult.Data.First(),
                        errors = []
                    };
                }

                return new AppResponses<TipoDocEntrante>
                {
                    success = false,
                    message = $"Imposible encontrar estructura tipo documento entrante ({idTipoDocEntrante})",
                    data = null,
                    errors =
                    [
                        new AppError
                        {
                            Type = "Field",
                            Field = "idTipoDocEntrante",
                            Message = "No se encontró tipo_doc_entrante para el id solicitado."
                        }
                    ]
                };
            }
            catch (Exception ex)
            {
                return new AppResponses<TipoDocEntrante>
                {
                    success = false,
                    message = "Inconsistencia funcion SolicitaEstructuraTipoDoEntrante " + ex.Message,
                    data = null,
                    errors =
                    [
                        new AppError
                        {
                            Type = "Exception",
                            Message = ex.Message
                        }
                    ]
                };
            }
        }

        public async Task<AppResponse<List<serviceIlistdrow>>>
            SolicitaListaTipoTramite(
                int idPlantilla,
                int utilTipoSimple,
                int utilTipo,
                string defaultDbAlias)
        {
            var resultado = new QueryResult<serviceIlistdrow>();

            try
            {
                // -------------------------------------------------
                // Configuración QueryOptions
                // -------------------------------------------------
                var queryOptions = new QueryOptions
                {
                    TableName = "tipo_doc_entrante",
                    Filters = new Dictionary<string, object>
                    {
                        { "util_radicacion_simple", utilTipoSimple },
                        { "system_plantilla_radicado_id_plantilla", idPlantilla },
                        { "tipo_tramite", utilTipo },
                        { "estado_tipo_documento", 1 }
                    },
                    OrderByFields = new List<OrderByField>
                    {
                        new OrderByField
                        {
                            Column = "Descripcion_Doc",
                            Direction = "ASC"
                        }
                    },
                    DefaultAlias = defaultDbAlias
                };

                // -------------------------------------------------
                // Ejecución DAPER
                // -------------------------------------------------
                var resultadoD = await _DaperCrudEngine
                    .GetAllAsync<TipoDocEntrante>(queryOptions);

                // -------------------------------------------------
                // Lista DropDown (incluye ítem vacío inicial) 
                // -------------------------------------------------
                var lista = new List<serviceIlistdrow>
                {
                    new serviceIlistdrow
                    {
                        idValue = null,
                        Value = "Seleccionar"
                    }
                };

                if (resultadoD.Success &&
                    resultadoD.Data != null &&
                    resultadoD.Data.Any())
                {
                    foreach (var item in resultadoD.Data)
                    {
                        lista.Add(new serviceIlistdrow
                        {
                            idValue = Convert.ToInt32(item.id_Tipo_Doc_Entrante),
                            Value = item.Descripcion_Doc
                        });
                    }

                    return new AppResponse<List<serviceIlistdrow>>
                    {
                        Success = true,
                        Message = "YES",
                        Data = lista,
                        Meta = AppMetaBuilder.Build(
                            resultadoD,
                            lista.Count,
                            lista.Count,
                            "TipoTramiteR.SolicitaListaTipoTramite",
                            ""
                        )
                    };
                }

                // -------------------------------------------------
                // Sin datos → solo ítem vacío (comportamiento original)
                // -------------------------------------------------
                return new AppResponse<List<serviceIlistdrow>>
                {
                    Success = true,
                    Message = "YES",
                    Data = lista,
                    Meta = AppMetaBuilder.Build(
                        resultadoD,
                        0,
                        0,
                        "TipoTramiteR.SolicitaListaTipoTramite",
                        ""
                    )
                };
            }
            catch (Exception ex)
            {
                return new AppResponse<List<serviceIlistdrow>>
                {
                    Success = false,
                    Message = "Error consultando tipos de trámite simple",
                    ErrorMessage = ex.Message,
                    Data = null,
                    Meta = AppMetaBuilder.Build(
                        resultado,
                        0,
                        0,
                        "TipoTramiteR.SolicitaListaTipoTramite",
                        ""
                    )
                };
            }
        }
    }
}

