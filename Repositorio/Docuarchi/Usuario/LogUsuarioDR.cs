using MiApp.Models.Models.Docuarchi.Usuario;
using MiApp.Repository.DataAccess;
using MiApp.Repository.ErrorController;
namespace MiApp.Repository.Repositorio.Docuarchi.Usuario
{
    public interface ILogUsuarioDR
    {
        Task<AppResponse<object>> RegistraLogUsuarioDocuarchi(
            int idUsuarioDocuarchi,
            string defaultAlias,
            string ipCliente,
            DateTime FechaRegistroLog,
            string jsonLog);
    }

    public class LogUsuarioDR : ILogUsuarioDR
    {
        private readonly IDapperCrudEngine _daperCrudEngine;
       

        public LogUsuarioDR(
            IDapperCrudEngine daperCrudEngine)
        {
            _daperCrudEngine = daperCrudEngine;
            
        }
        /// <summary>
        /// 2025-12-04
        /// Miguel Angel Urueta Miranda
        /// Registra log del usuario DocuArchi
        /// </summary>
        /// <param name="idUsuarioDocuarchi"></param>
        /// <param name="defaultAlias"></param>
        /// <param name="ipCliente"></param>
        /// <param name="FechaRegistroLog"></param>
        /// <param name="jsonLog"></param>
        /// <returns></returns>
        public async Task<AppResponse<object>> RegistraLogUsuarioDocuarchi(
            int idUsuarioDocuarchi,
            string defaultAlias,
            string ipCliente,
            DateTime FechaRegistroLog,
            string jsonLog)
        {
            try
            {
                var log = new LogUsuario
                {
                    Direccion_ip_Nombre = ipCliente,
                    Usuario_Workflow_idU_suario = idUsuarioDocuarchi,
                    Fecha_Inicio_Seccion = FechaRegistroLog,
                    Valor_Log = jsonLog
                };

                // ----------------------------------------------------------
                // 4️⃣ OPCIONES PARA INSERT
                // ----------------------------------------------------------
                var options = new QueryOptions
                {
                    TableName = "log_usuario",
                    DefaultAlias = defaultAlias,
                    EnableAudit = true
                };

                // ----------------------------------------------------------
                // 5️⃣ INSERTAR LOG EN BD
                // ----------------------------------------------------------
                var result = await _daperCrudEngine.InsertAsync(options, log, "", false);

                return new AppResponse<object>
                {
                    Success = result.Success,
                    Message = result.Message,
                    ErrorMessage = result.ErrorMessage,
                    Data = result.Data
                };
            }
            catch (Exception ex)
            {
                return new AppResponse<object>
                {
                    Success = false,
                    Message = "Error registrando log usuario docuarchi: " + ex.Message,
                    ErrorMessage = ex.Message,
                    Data = null
                };
            }
        }
    }
}

