using MiApp.Repository.Repositorio.DataAccess;

using MiApp.Models.Models.Workflow.Grupo;
using MiApp.Repository.DataAccess;
using MiApp.Repository.ErrorController;
namespace MiApp.Repository.Repositorio.Workflow.Grupo
{
    public interface IGruposWorkflowR
    {
        Task<AppResponse<GruposWorkflow>> SolicitaEstructuraGrupoWorkflow(int idGrupo, string defaultDbAlias);
        Task<AppResponse<GruposWorkflow>> SolicitaIdActividadRelacionadaGrupo(int idGrupo, string defaultDbAlias);

        Task<AppResponse<GruposWorkflow>> SolicitaIdActividadRelacionadaGrupo(int idGrupo, string defaultDbAlias, DatabaseOperationDiagnostics? diagnostic);
    }

    public class GruposWorkflowR : IGruposWorkflowR
    {
        private readonly IDapperCrudEngine _daperCrudEngine;

        public GruposWorkflowR(IDapperCrudEngine daperCrudEngine)
        {
            _daperCrudEngine = daperCrudEngine;
        }

        /// <summary>
        /// Solicita la estructura de un grupo workflow
        /// Fecha 2025-10-14
        /// Ing: Miguel Angel Urueta Miranda
        /// </summary>
        public async Task<AppResponse<GruposWorkflow>> SolicitaEstructuraGrupoWorkflow(
            int idGrupo,
            string defaultDbAlias)
        {
            var resultado = new QueryResult<GruposWorkflow>();

            try
            {
                var queryOptions = new QueryOptions
                {
                    TableName = "grupos_workflow",
                    Filters = new Dictionary<string, object>
                    {
                        { "Id_Grupo", idGrupo }
                    },
                    OrderByFields = new List<OrderByField>
                    {
                        new OrderByField { Column = "Id_Grupo", Direction = "DESC" }
                    },
                    Limit = 1,
                    DefaultAlias = defaultDbAlias
                };

                var resultadoD = await _daperCrudEngine.GetAllAsync<GruposWorkflow>(queryOptions);

                if (resultadoD.Success && resultadoD.Data != null && resultadoD.Data.Any())
                {
                    return new AppResponse<GruposWorkflow>
                    {
                        Success = true,
                        Message = "YES",
                        Data = resultadoD.Data.FirstOrDefault(),
                        Meta = AppMetaBuilder.Build(resultadoD, 1, 1, "GruposWorkflowR.SolicitaEstructuraGrupoWorkflow", "")
                    };
                }
                else
                {
                    return new AppResponse<GruposWorkflow>
                    {
                        Success = false,
                        Message = "Ups, no encontramos tu usuario.",
                        ErrorMessage = resultadoD.Message,
                        Data = null,
                        Meta = AppMetaBuilder.Build(resultadoD, 1, 1, "GruposWorkflowR.SolicitaEstructuraGrupoWorkflow", "")
                    };
                }
            }
            catch (Exception ex)
            {
                return new AppResponse<GruposWorkflow>
                {
                    Success = false,
                    Message = "Error consultando intervalo de alarma.",
                    ErrorMessage = ex.Message,
                    Data = null,
                    Meta = AppMetaBuilder.Build(resultado, 1, 1, "GruposWorkflowR.SolicitaEstructuraGrupoWorkflow", "")
                };
            }
        }

        /// <summary>
        /// Solicita solo el Id_Actividad relacionado al grupo
        /// </summary>
        public async Task<AppResponse<GruposWorkflow>> SolicitaIdActividadRelacionadaGrupo(
            int idGrupo,
            string defaultDbAlias)
            => await SolicitaIdActividadRelacionadaGrupo(idGrupo, defaultDbAlias, null);

        public async Task<AppResponse<GruposWorkflow>> SolicitaIdActividadRelacionadaGrupo(
            int idGrupo,
            string defaultDbAlias, DatabaseOperationDiagnostics? diagnostic)
        {
            var resultado = new QueryResult<GruposWorkflow>();

            try
            {
                var queryOptions = new QueryOptions
                {
                    TableName = "grupos_workflow",
                    Filters = new Dictionary<string, object>
                    {
                        { "Id_Grupo", idGrupo }
                    },
                    OrderByFields = new List<OrderByField>
                    {
                        new OrderByField { Column = "Id_Grupo", Direction = "DESC" }
                    },
                    Limit = 1,
                    DefaultAlias = defaultDbAlias,
                    Columns = new List<string> { "id_Actividad" }
                };

                var resultadoD = await _daperCrudEngine.GetAllAsync<GruposWorkflow>(queryOptions);
                if (!resultadoD.Success) diagnostic?.Capture("read-wf-group", resultadoD.Cause);

                if (resultadoD.Success && resultadoD.Data != null && resultadoD.Data.Any())
                {
                    return new AppResponse<GruposWorkflow>
                    {
                        Success = true,
                        Message = "YES",
                        Data = resultadoD.Data.FirstOrDefault(),
                        Meta = AppMetaBuilder.Build(resultadoD, 1, 1, "GruposWorkflowR.SolicitaIdActividadRelacionadaGrupo", "")
                    };
                }
                else
                {
                    return new AppResponse<GruposWorkflow>
                    {
                        Success = false,
                        Message = "Ups, no encontramos tu usuario.",
                        ErrorMessage = resultadoD.Message,
                        Data = null,
                        Meta = AppMetaBuilder.Build(resultadoD, 1, 1, "GruposWorkflowR.SolicitaIdActividadRelacionadaGrupo", "")
                    };
                }
            }
            catch (Exception ex)
            {
                diagnostic?.Capture("read-wf-group", ex);
                return new AppResponse<GruposWorkflow>
                {
                    Success = false,
                    Message = "Error consultando intervalo de alarma.",
                    ErrorMessage = ex.Message,
                    Data = null,
                    Meta = AppMetaBuilder.Build(resultado, 1, 1, "GruposWorkflowR.SolicitaIdActividadRelacionadaGrupo", "")
                };
            }
        }
    }
}

