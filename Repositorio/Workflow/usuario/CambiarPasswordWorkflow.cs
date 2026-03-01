using MiApp.DTOs.DTOs.Errors;
using MiApp.DTOs.DTOs.Utilidades;
using Microsoft.Extensions.Logging;
using MiApp.Repository.DataAccess;
namespace MiApp.Repository.Repositorio.Workflow.usuario
{
    public interface IPasswordWorkflowService
    {
        Task<AppResponses<object>> CambiarPasswordWorkflow(
            int userId,
            string encrypted,
            string defaultAlias
        );
    }

    public class PasswordWorkflowService : IPasswordWorkflowService
    {
        private readonly ILogger<PasswordWorkflowService> _logger;
        //private readonly IPasswordEncryptHelper _passwordEncryptHelper;
        private readonly IDapperCrudEngine _dapper;

        public PasswordWorkflowService(
            ILogger<PasswordWorkflowService> logger, IDapperCrudEngine dapper)
           
        {
            _logger = logger;
            _dapper = dapper;
        }

        public async Task<AppResponses<object>> CambiarPasswordWorkflow(
            int userId,
            string encrypted,
            string defaultAlias
        )
        {
            try
            {
                var _paswordChange = new Dictionary<string, object> { { "pasw_encript", encrypted } };
                var options = new QueryOptions
                {
                    TableName = "usuario_workflow",
                    Filters = new Dictionary<string, object>
                {
                  { "idU_suario", userId }
                }, DefaultAlias= defaultAlias
                };
                var result = await _dapper.UpdateAsync(options, _paswordChange, "");
                if (!result.Success)
                {
                    return new AppResponses<object>
                    {
                        success = false,
                        message = result.Message,
                        errors = new[] {
                            new AppError
                            {
                                Type = "Errror validacion",
                                Message = result.Message,
                                Field = "PASW_ENCRIPT"
                            }
                        },
                        data = null
                    };
                }
                return new AppResponses<object>
                {
                    success = true,
                    message = "YES",
                    data = null,
                    errors = []
                };
            }
            catch (Exception ex)
            {
                

                return new AppResponses<object>
                {
                    success = false,
                    message = "Ocurrió un error inesperado al cambiar la contraseña.",
                    errors = new[]
                    {
                    new AppError
                    {
                        Type = "System",
                        Field = "Exception",
                        Message = ex.Message
                    }
                },
                    data = null
                };
            }
        }
    }

}
