
using MiApp.DTOs.DTOs.General;
using MiApp.Models.Models.Radicacion.PlantillaRadicado;
using MiApp.Repository.DataAccess;
using MiApp.Repository.ErrorController;

namespace MiApp.Repository.Repositorio.Radicador.PlantillaRadicado
{
    public interface IRaRadTipoRadicacionR
    {
        Task<AppResponse<List<Class_service_ilist_drowlist>>>
            SolicitaListaTipoRadicado(string defaultDbAlias);
    }
    public class RaRadTipoRadicacionR : IRaRadTipoRadicacionR
    {
        private readonly IDapperCrudEngine _DaperCrudEngine;

        public RaRadTipoRadicacionR(IDapperCrudEngine daperCrudEngine)
        {
            _DaperCrudEngine = daperCrudEngine;
        }

        /// <summary>
        /// Funcion que solicita la lista de tipos de radicados.
        /// Ing. Miguel Angel Urueta Miranda — 2025-11-06
        /// </summary>
        public async Task<AppResponse<List<Class_service_ilist_drowlist>>>
            SolicitaListaTipoRadicado(string defaultDbAlias)
        {
            var Resultado = new QueryResult<Class_service_ilist_drowlist>();

            try
            {
                var queryOptions = new QueryOptions
                {
                    TableName = "ra_rad_tipo_radicacion",
                    OrderByFields = new List<OrderByField>
                    {
                        new OrderByField { Column = "IdTipoRadicado", Direction = "DESC" }
                    },
                    DefaultAlias = defaultDbAlias
                };

                var resultadoD = await _DaperCrudEngine.GetAllAsync<RaRadTipoRadicacion>(queryOptions);

                var lista = new List<Class_service_ilist_drowlist>
                {
                    // Item inicial como en la lógica original VB
                    new Class_service_ilist_drowlist
                    {
                        id_value = "-1",
                        value_campo = ""
                    }
                };

                if (resultadoD.Success && resultadoD.Data != null && resultadoD.Data.Any())
                {
                    foreach (var item in resultadoD.Data)
                    {
                        lista.Add(new Class_service_ilist_drowlist
                        {
                            id_value = item.IdTipoRadicado.ToString(),
                            value_campo = item.TipoRadicado
                        });
                    }

                    return new AppResponse<List<Class_service_ilist_drowlist>>
                    {
                        Success = true,
                        Message = "YES",
                        Data = lista,
                        Meta = AppMetaBuilder.Build(resultadoD, lista.Count, lista.Count,
                                "RaRadTipoRadicacionR.SolicitaListaTipoRadicado", "")
                    };
                }
                else
                {
                    return new AppResponse<List<Class_service_ilist_drowlist>>
                    {
                        Success = true,
                        Message = "YES",
                        Data = lista,
                        Meta = AppMetaBuilder.Build(resultadoD, 0, 0,
                                "RaRadTipoRadicacionR.SolicitaListaTipoRadicado", "")
                    };
                }
            }
            catch (Exception ex)
            {
                return new AppResponse<List<Class_service_ilist_drowlist>>
                {
                    Success = false,
                    Message = "Error consultando tipos de radicado",
                    ErrorMessage = ex.Message,
                    Data = null,
                    Meta = AppMetaBuilder.Build(Resultado, 0, 0,
                            "RaRadTipoRadicacionR.SolicitaListaTipoRadicado", "")
                };
            }
        }
    }
}

