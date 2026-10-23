using MiApp.Repository.Repositorio.DataAccess;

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
        Task<AppResponses<SystemPlantillaRadicado>> SolicitaEstructuraPlantillaRadicacionDefault(
            string defaultDbAlias
        );

        Task<AppResponses<SystemPlantillaRadicado>> SolicitaEstructuraPlantillaRadicacionDefault(
            string defaultDbAlias
        , DatabaseOperationDiagnostics? diagnostic);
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
        /// <summary>
        /// Retrieves the default template structure for document filing from the specified database.
        /// </summary>
        /// <remarks>If the default template is not found or an error occurs during retrieval, the
        /// response will indicate failure and include error details. The method does not throw exceptions for missing
        /// templates; instead, errors are returned in the response object.</remarks>
        /// <param name="defaultDbAlias">The alias of the database from which to retrieve the default document filing template. Cannot be null or
        /// empty.</param>
        /// <returns>A task that represents the asynchronous operation. The task result contains an
        /// AppResponses<SystemPlantillaRadicado> object with the default template if found; otherwise, an error
        /// response indicating that the default template could not be found.</returns>
        public async Task<AppResponses<SystemPlantillaRadicado>> SolicitaEstructuraPlantillaRadicacionDefault(
            string defaultDbAlias
        )
            => await SolicitaEstructuraPlantillaRadicacionDefault(defaultDbAlias, null);

        public async Task<AppResponses<SystemPlantillaRadicado>> SolicitaEstructuraPlantillaRadicacionDefault(
            string defaultDbAlias
        , DatabaseOperationDiagnostics? diagnostic)
        {
            var Resultado = new QueryResult<SystemPlantillaRadicado>();

            try
            {
                var queryOptions = new QueryOptions
                {
                    TableName = "system_plantilla_radicado",
                    Filters = new Dictionary<string, object>
                    {
                        { "util_default_radicado", 1 }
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
                if (!resultadoD.Success) diagnostic?.Capture("read-da-template", resultadoD.Cause);
                if (resultadoD.Success && resultadoD.Data != null && resultadoD.Data.Any())
                {
                    return new AppResponses<SystemPlantillaRadicado>
                    {
                        success = true,
                        message = "YES",
                        data = resultadoD.Data.FirstOrDefault(),
                        errors = [] 
                    };
                }

                return new AppResponses<SystemPlantillaRadicado>
                {
                    success = false,
                    message = "No se pudo encontrar la plantilla de radicación por defecto. Por favor, contacte a su administrador." + resultadoD.Message,
                    errors = new[]
                    {
                        new AppError
                        {
                            Field = "PLANTILLA_RADICACION_DEFAULT_NOT_FOUND",
                            Message = "No se pudo encontrar la plantilla de radicación por defecto. Por favor, contacte a su administrador." + resultadoD.Message,
                            Type = "NotFound"
                        }
                    } ,
                    data = null,
                };
            }
            catch (Exception ex)
            {
                diagnostic?.Capture("read-da-template", ex);
                return new AppResponses<SystemPlantillaRadicado>
                {
                    success = false,
                    message = ex.Message,
                    data = null,
                    errors = new[]
                    {
                        new AppError
                        {
                            Field = "PLANTILLA_RADICACION_DEFAULT_NOT_FOUND",
                            Message = "No se pudo encontrar la plantilla de radicación por defecto. Por favor, contacte a su administrador." + ex.Message,
                            Type = "NotFound"
                        }
                    }
                };
            }
        }
    }
}

