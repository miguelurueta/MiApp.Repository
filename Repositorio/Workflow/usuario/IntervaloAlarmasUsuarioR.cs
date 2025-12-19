
using MiApp.Models.Models.Workflow.Usuario;
using MiApp.Repository.DataAccess;
using MiApp.Repository.ErrorController;
namespace MiApp.Repository.Repositorio.Workflow.usuario
{
    public interface IIntervaloAlarmasUsuarioR
    {
        Task<AppResponse<IntervaloAlarmasUsuario>> SolicitaIntervaloUsuarioWorkflow(
            int idUsuarioWorkflow,
            string defaultDbAlias);
    }

    public class IntervaloAlarmasUsuarioR : IIntervaloAlarmasUsuarioR
    {
        private readonly IDapperCrudEngine _DaperCrudEngine;

        public IntervaloAlarmasUsuarioR(IDapperCrudEngine daperCrudEngine)
        {
            _DaperCrudEngine = daperCrudEngine;
        }

        /// <summary>
        /// Solicita el intervalo del usuario workflow.
        /// Fecha : 2025-10-10
        /// </summary>
        public async Task<AppResponse<IntervaloAlarmasUsuario>> SolicitaIntervaloUsuarioWorkflow(
            int idUsuarioWorkflow,
            string defaultDbAlias)
        {
            var resultado = new QueryResult<IntervaloAlarmasUsuario>();

            try
            {
                var queryOptionsEmp = new QueryOptions
                {
                    TableName = "intervalo_alarmas_usuario",
                    Filters = new Dictionary<string, object>
                    {
                        { "Usuario_Workflow_idu_suario", idUsuarioWorkflow }
                    },
                    OrderByFields = new List<OrderByField>
                    {
                        new OrderByField { Column = "Usuario_Workflow_idu_suario", Direction = "DESC" }
                    },
                    Limit = 1,
                    DefaultAlias = defaultDbAlias
                };

                var resultadoD = await _DaperCrudEngine
                    .GetAllAsync<IntervaloAlarmasUsuario>(queryOptionsEmp);

                if (resultadoD.Success && resultadoD.Data != null)
                {
                    return new AppResponse<IntervaloAlarmasUsuario>
                    {
                        Success = true,
                        Message = "YES",
                        Data = resultadoD.Data.FirstOrDefault(),
                        Meta = AppMetaBuilder.Build(resultadoD, 1, 1,
                            "IntervaloAlarmasUsuarioR.SolicitaIntervaloUsuarioWorkflow", "")
                    };
                }
                else
                {
                    return new AppResponse<IntervaloAlarmasUsuario>
                    {
                        Success = false,
                        Message = "Ups, no encontramos tu usuario.",
                        ErrorMessage = resultadoD.Message,
                        Data = null,
                        Meta = AppMetaBuilder.Build(resultadoD, 1, 1,
                            "IntervaloAlarmasUsuarioR.SolicitaIntervaloUsuarioWorkflow", "")
                    };
                }
            }
            catch (Exception ex)
            {
                return new AppResponse<IntervaloAlarmasUsuario>
                {
                    Success = false,
                    Message = "Error consultando intervalo de alarma.",
                    ErrorMessage = ex.Message,
                    Data = null,
                    Meta = AppMetaBuilder.Build(resultado, 1, 1,
                        "IntervaloAlarmasUsuarioR.SolicitaIntervaloUsuarioWorkflow", "")
                };
            }
        }
    }
}
