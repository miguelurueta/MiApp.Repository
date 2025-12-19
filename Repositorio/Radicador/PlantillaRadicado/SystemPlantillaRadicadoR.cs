
using MiApp.Models.Models.Radicacion.PlantillaRadicado;
using MiApp.Repository.DataAccess;
using MiApp.Repository.ErrorController;

namespace MiApp.Repository.Repositorio.Radicador.PlantillaRadicado
{
    public interface ISystemPlantillaRadicadoR
    {
        Task<AppResponse<SystemPlantillaRadicado>> SolicitaEstructuraPlantillaRadicacion(
            int IdPlantila,
            string defaultDbAlias
        );
    }

    public class SystemPlantillaRadicadoR : ISystemPlantillaRadicadoR
    {
        private readonly IDapperCrudEngine _DaperCrudEngine;

        public SystemPlantillaRadicadoR(IDapperCrudEngine daperCrudEngine)
        {
            _DaperCrudEngine = daperCrudEngine;
        }

        /// <summary>
        /// Solicita la estructura de una plantilla de radicación
        /// Ing. Miguel Angel Urueta Miranda
        /// 2025-11-05
        /// </summary>
        /// <param name="IdPlantila"></param>
        /// <param name="defaultDbAlias"></param>
        /// <returns></returns>
        public async Task<AppResponse<SystemPlantillaRadicado>> SolicitaEstructuraPlantillaRadicacion(
            int IdPlantila,
            string defaultDbAlias
        )
        {
            var Resultado = new QueryResult<SystemPlantillaRadicado>();

            try
            {
                var queryOptions = new QueryOptions
                {
                    TableName = "system_plantilla_radicado",
                    Filters = new Dictionary<string, object>
                    {
                        { "id_Plantilla", IdPlantila }
                    },
                    OrderByFields = new List<OrderByField>
                    {
                        new OrderByField
                        {
                            Column = "id_Plantilla",
                            Direction = "DESC"
                        }
                    },
                    Limit = 1,
                    DefaultAlias = defaultDbAlias
                };

                var resultadoD = await _DaperCrudEngine.GetAllAsync<SystemPlantillaRadicado>(queryOptions);

                if (resultadoD.Success && resultadoD.Data != null && resultadoD.Data.Any())
                {
                    return new AppResponse<SystemPlantillaRadicado>
                    {
                        Success = true,
                        Message = "YES",
                        Data = resultadoD.Data.FirstOrDefault(),
                        Meta = AppMetaBuilder.Build(
                            resultadoD,
                            1,
                            1,
                            "SystemPlantillaRadicadoR.SolicitaEstructuraPlantillaRadicacion",
                            ""
                        )
                    };
                }

                return new AppResponse<SystemPlantillaRadicado>
                {
                    Success = false,
                    Message = "Impsosible encontrar la estructura de la ruta workflow",
                    ErrorMessage = resultadoD.Message,
                    Data = null,
                    Meta = AppMetaBuilder.Build(
                        resultadoD,
                        1,
                        1,
                        "SystemPlantillaRadicadoR.SolicitaEstructuraPlantillaRadicacion",
                        ""
                    )
                };
            }
            catch (Exception ex)
            {
                return new AppResponse<SystemPlantillaRadicado>
                {
                    Success = false,
                    Message = "Error consultando estructura ruta workflow.",
                    ErrorMessage = ex.Message,
                    Data = null,
                    Meta = AppMetaBuilder.Build(
                        Resultado,
                        1,
                        1,
                        "SystemPlantillaRadicadoR.SolicitaEstructuraPlantillaRadicacion",
                        ""
                    )
                };
            }
        }
    }
}

