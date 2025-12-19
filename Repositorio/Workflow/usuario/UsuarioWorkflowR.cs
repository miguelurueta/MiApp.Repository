using MiApp.Models.Models.Workflow;
using MiApp.Models.Models.Workflow.Usuario;
using MiApp.Repository.DataAccess;
using MiApp.Repository.ErrorController;
using MiApp.Repository.Repositorio.DataAccess;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;
namespace MiApp.Repository.Repositorio.Workflow.usuario
{
    public interface IUsuarioWorkflowR {
        Task<AppResponse<UsuarioWorkflow>> SolicitaEstructuraUserWorkflow(string user,string defaultDbAlias);
        Task<AppResponse<UsuarioWorkflow>> SolicitaEstructuraIdUsuarioWorkflowId(int idUsuarioWorkflow,string defaultDbAlias);
    }
    public class UsuarioWorkflowR: IUsuarioWorkflowR
    {
        private readonly IDapperCrudEngine _DaperCrudEngine;

        public UsuarioWorkflowR(IDapperCrudEngine daperCrudEngine)
        {
            _DaperCrudEngine = daperCrudEngine;
        }

        /// <summary>
        /// Fecha 2025-10-08
        /// Ing : Miguel Angel Urueta Miranda
        /// </summary>
        /// <param name="user"></param>
        /// <param name="defaultDbAlias"></param>
        /// <returns></returns>
        public async Task<AppResponse<UsuarioWorkflow>> SolicitaEstructuraUserWorkflow(string user,string defaultDbAlias)
        {
            var resultado = new QueryResult<UsuarioWorkflow>();

            try
            {
                var queryOptions = new QueryOptions
                {
                    TableName = "usuario_workflow",
                    Filters = new Dictionary<string, object>
                {
                    { "login_Usuario", user }
                },
                    OrderByFields = new List<OrderByField>
                {
                    new OrderByField { Column = "Login_Usuario", Direction = "DESC" }
                },
                    Limit = 1,
                    DefaultAlias = defaultDbAlias
                };

                var resultadoD = await _DaperCrudEngine.GetAllAsync<UsuarioWorkflow>(queryOptions);

                if (resultadoD.Success && resultadoD.Data != null && resultadoD.Data.Any())
                {
                    return new AppResponse<UsuarioWorkflow>
                    {
                        Success = true,
                        Message = "YES",
                        Data = resultadoD.Data.FirstOrDefault(),
                        Meta = AppMetaBuilder.Build(
                            resultadoD,
                            1,
                            1,
                            "UsuarioWorkflowR.SolicitaEstructuraUserWorkflow",
                            "")
                    };
                }
                else
                {
                    return new AppResponse<UsuarioWorkflow>
                    {
                        Success = false,
                        Message = "Ups, no encontramos tu usuario.",
                        ErrorMessage = resultadoD.Message,
                        Data = null,
                        Meta = AppMetaBuilder.Build(
                            resultadoD,
                            1,
                            1,
                            "UsuarioWorkflowR.SolicitaEstructuraUserWorkflow",
                            "")
                    };
                }
            }
            catch (Exception ex)
            {
                return new AppResponse<UsuarioWorkflow>
                {
                    Success = false,
                    Message = "Error consultando usuario workflow.",
                    ErrorMessage = ex.Message,
                    Data = null,
                    Meta = AppMetaBuilder.Build(
                        resultado,
                        1,
                        1,
                        "UsuarioWorkflowR.SolicitaEstructuraUserWorkflow",
                        "")
                };
            }
        }
        public async Task<AppResponse<UsuarioWorkflow>> SolicitaEstructuraIdUsuarioWorkflowId(int idUsuarioWorkflow,string defaultDbAlias)
        {
            var resultado = new QueryResult<UsuarioWorkflow>();
            try
            {
                var queryOptions = new QueryOptions
                {
                    TableName = "usuario_workflow",
                    Filters = new Dictionary<string, object>
            {
                { "idU_suario", idUsuarioWorkflow }
            },
                    OrderByFields = new List<OrderByField>
            {
                new OrderByField { Column = "idU_suario", Direction = "DESC" }
            },
                    Limit = 1,
                    DefaultAlias = defaultDbAlias
                };

                var resultadoD = await _DaperCrudEngine.GetAllAsync<UsuarioWorkflow>(queryOptions);

                if (resultadoD.Success && resultadoD.Data != null && resultadoD.Data.Any())
                {
                    return new AppResponse<UsuarioWorkflow>
                    {
                        Success = true,
                        Message = "YES",
                        Data = resultadoD.Data.FirstOrDefault(),
                        Meta = AppMetaBuilder.Build(resultadoD, 1, 1,
                            "GestorModuloR.SolicitaEstructuraIdUsuarioWorkflow", "")
                    };
                }
                else
                {
                    return new AppResponse<UsuarioWorkflow>
                    {
                        Success = false,
                        Message = "Ups, no encontramos tu usuario.",
                        ErrorMessage = resultadoD.Message,
                        Data = null,
                        Meta = AppMetaBuilder.Build(resultadoD, 1, 1,
                            "GestorModuloR.SolicitaEstructuraIdUsuarioWorkflow", "")
                    };
                }
            }
            catch (Exception ex)
            {
                return new AppResponse<UsuarioWorkflow>
                {
                    Success = false,
                    Message = "Error consultando usuario workflow.",
                    ErrorMessage = ex.Message,
                    Data = null,
                    Meta = AppMetaBuilder.Build(resultado, 1, 1,
                        "GestorModuloR.SolicitaEstructuraIdUsuarioWorkflow", "")
                };
            }
        }

    }
}
