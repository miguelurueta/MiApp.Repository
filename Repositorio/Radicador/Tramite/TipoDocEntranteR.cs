
using MiApp.DTOs.DTOs.General;
using MiApp.Models.Models.Radicacion.TipoTramite;
using MiApp.Repository.DataAccess;
using MiApp.Repository.ErrorController;


namespace MiApp.Repository.Repositorio.Radicador.Tramite
{
    public interface ITipoDocEntranteR
    {
        Task<AppResponse<List<Class_service_ilist_drowlist>>>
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

        public async Task<AppResponse<List<Class_service_ilist_drowlist>>>
            SolicitaListaTipoTramite(
                int idPlantilla,
                int utilTipoSimple,
                int utilTipo,
                string defaultDbAlias)
        {
            var resultado = new QueryResult<Class_service_ilist_drowlist>();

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
                var lista = new List<Class_service_ilist_drowlist>
                {
                    new Class_service_ilist_drowlist
                    {
                        id_value = "-1",
                        value_campo = string.Empty
                    }
                };

                if (resultadoD.Success &&
                    resultadoD.Data != null &&
                    resultadoD.Data.Any())
                {
                    foreach (var item in resultadoD.Data)
                    {
                        lista.Add(new Class_service_ilist_drowlist
                        {
                            id_value = item.id_Tipo_Doc_Entrante.ToString(),
                            value_campo = item.Descripcion_Doc
                        });
                    }

                    return new AppResponse<List<Class_service_ilist_drowlist>>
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
                return new AppResponse<List<Class_service_ilist_drowlist>>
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
                return new AppResponse<List<Class_service_ilist_drowlist>>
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

