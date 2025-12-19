
using MiApp.Models.Models.Workflow.Usuario;
using MiApp.Repository.DataAccess;
using MiApp.Repository.ErrorController;
namespace MiApp.Repository.Repositorio.Workflow.Usuario
{
    public interface ILogUsuarioR
    {
        Task<AppResponse<object>> RegistraLogUsuarioWorkflow(
            int idUsuarioWorkflow,
            string defaultAlias,
            String ipCliente,
            DateTime fechaFormateada,
            string jsonLog);
    }

    public class LogUsuarioR : ILogUsuarioR
    {
        private readonly IDapperCrudEngine _daperCrudEngine;

        public LogUsuarioR(IDapperCrudEngine daperCrudEngine)
        {
            _daperCrudEngine = daperCrudEngine;
        }

        /// <summary>
        /// Registra log del usuario workflow
        /// Ing. Miguel Ángel Urueta Miranda – 2025-10-11
        /// </summary>
        public async Task<AppResponse<object>> RegistraLogUsuarioWorkflow(
            int idUsuarioWorkflow,
            string defaultAlias,
            String ipCliente,
            DateTime fechaFormateada,
            string jsonLog)
        {
            try
            {
               

                // Construcción del objeto log
                var logUsuario = new LogUsuario
                {
                    Direccion_ip_Nombre = ipCliente,
                    Usuario_Workflow_idU_suario = idUsuarioWorkflow,
                    Fecha_Inicio_Seccion = fechaFormateada,
                    Valor_Log = jsonLog
                };

                var options = new QueryOptions
                {
                    TableName = "log_usuario",
                    DefaultAlias = defaultAlias,
                    EnableAudit = true
                };

                var resultadoInsert = await _daperCrudEngine.InsertAsync(
                    options,
                    logUsuario,
                    "",
                    false);

                return new AppResponse<object>
                {
                    Success = resultadoInsert.Success,
                    Message = resultadoInsert.Message,
                    ErrorMessage = resultadoInsert.ErrorMessage,
                    Data = resultadoInsert.Data
                };
            }
            catch (Exception ex)
            {
                return new AppResponse<object>
                {
                    Success = false,
                    Message = $"Error registrando log usuario workflow: {ex.Message}",
                    ErrorMessage = ex.Message,
                    Data = null
                };
            }
        }

        
    }
}
