using MiApp.Repository.Repositorio.DataAccess;
using System.Data;

using MiApp.DTOs.DTOs.Errors;
using MiApp.DTOs.DTOs.Utilidades;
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
        /// <summary>Consulta la única activa de la dirección y comprueba su marca predeterminada, sin modificar configuración.</summary>
        /// <param name="defaultDbAlias">Alias resuelto en el contexto autenticado.</param>
        /// <param name="direccion">Dirección documental obligatoria, distinta de modalidad o módulo.</param>
        /// <param name="diagnostico">Captura interna opcional de la causa disponible; no debe serializarse.</param>
        /// <returns>Plantilla válida o rechazo controlado de configuración/proveedor.</returns>
        Task<AppResponses<SystemPlantillaRadicado>> ConsultarPlantillaPredeterminadaPorDireccionAsync(
            string defaultDbAlias, DireccionPlantillaRadicacion direccion, DatabaseOperationDiagnostics? diagnostico = null);

        /// <summary>Revalida selección e identidad dentro de la transacción que protege las escrituras del llamador.</summary>
        /// <param name="defaultDbAlias">Alias autenticado correspondiente a la conexión recibida.</param>
        /// <param name="direccion">Dirección documental que debe mantenerse vigente.</param>
        /// <param name="idPlantillaEsperada">Identidad prevalidada que no puede sustituirse silenciosamente.</param>
        /// <param name="conexion">Conexión abierta, propiedad del llamador.</param>
        /// <param name="transaccion">Transacción activa del llamador, que este método no confirma ni revierte.</param>
        /// <param name="diagnostico">Captura interna opcional de la causa disponible.</param>
        /// <returns>La misma plantilla operativa o un rechazo antes de consumir/escribir.</returns>
        Task<AppResponses<SystemPlantillaRadicado>> RevalidarPlantillaPredeterminadaPorDireccionAsync(
            string defaultDbAlias, DireccionPlantillaRadicacion direccion, int idPlantillaEsperada,
            IDbConnection conexion, IDbTransaction transaccion, DatabaseOperationDiagnostics? diagnostico = null);
    }

    public partial class SystemPlantillaRadicadoR : ISystemPlantillaRadicadoR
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
