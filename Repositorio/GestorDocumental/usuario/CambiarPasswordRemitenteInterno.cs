using MiApp.DTOs.DTOs.Errors;
using MiApp.DTOs.DTOs.Utilidades;
using MiApp.Repository.DataAccess;
using Microsoft.Extensions.Logging;
using System;
using System.Collections.Generic;
using System.Text;

namespace MiApp.Repository.Repositorio.GestorDocumental.usuario
{
    public interface IRemitenteInternoPasswordService
    {
        Task<AppResponses<object>> CambiarPasswordRemitenteInterno(
            int userId,
            string newPassword,
            string defaultAlias
        );
    }
    
    public class RemitenteInternoPasswordService : IRemitenteInternoPasswordService
    {
        private readonly ILogger<RemitenteInternoPasswordService> _logger;
        
        private readonly IDapperCrudEngine _dapper;

        public RemitenteInternoPasswordService(
            ILogger<RemitenteInternoPasswordService> logger,
          IDapperCrudEngine dapper)
        {
            _logger = logger;
            _dapper = dapper;
        }

        public async Task<AppResponses<object>> CambiarPasswordRemitenteInterno(
            int userId,
            string encrypted,
            string defaultAlias
        )
        {
            try
            {
                var _paswordChange = new Dictionary<string, object> { { "PASW_ENCRIPT", encrypted } };
                var options = new QueryOptions
                {
                    TableName = "remit_dest_interno",
                    Filters = new Dictionary<string, object>
                {
                  { "id_Remit_Dest_Int", userId }
                },
                    DefaultAlias = defaultAlias
                };
                var result = await _dapper.UpdateAsync(options, _paswordChange,"");
                if (!result.Success)
                {
                    return new AppResponses<object>
                    {
                        success = false,
                        message = result.Message,
                        errors = new[] { 
                            new AppError
                            {
                                Type="Errror validacion", 
                                Message=result.Message,
                                 Field="PASW_ENCRIPT"
                            }
                        } ,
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
                _logger.LogError(ex, "Error en CambiarPasswordRemitenteInterno | uid={UserId}", userId);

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
