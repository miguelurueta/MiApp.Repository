using MiApp.DTOs.DTOs.Errors;
using MiApp.DTOs.DTOs.Utilidades;
using MiApp.Models.Models.Workflow.Usuario;
using MiApp.Repository.DataAccess;
using MiApp.Repository.Repositorio.DataAccess;

namespace MiApp.Repository.Repositorio.Workflow.usuario
{
    /// <summary>
    /// Repository para consultar la configuracion de listado asociada a un usuario workflow.
    /// </summary>
    public interface ISolicitaConfiguracionListaUsuarioWorkflowRepository
    {
        /// <summary>
        /// Obtiene el registro de configuracion de lista workflow asociado a un usuario.
        /// </summary>
        /// <param name="idUsuarioWorkflow">Identificador del usuario workflow.</param>
        /// <param name="defaultDbAlias">Alias de base de datos sobre el que se ejecuta la consulta.</param>
        /// <returns>
        /// AppResponses con el registro tipado de <c>configuracion_usuario</c>.
        /// Si no existen registros validos retorna success=true, data=null y message="Sin resultados".
        /// Si ocurre una excepcion retorna success=false con el detalle en errors.
        /// </returns>
        Task<AppResponses<configuracionUsuarioDTO?>> SolicitaConfiguracionListaUsuarioWorkflowAsync(
            int idUsuarioWorkflow,
            string defaultDbAlias);
    }

    /// <summary>
    /// Implementacion del repository de configuracion de lista de usuario workflow.
    /// </summary>
    public sealed class SolicitaConfiguracionListaUsuarioWorkflowRepository : ISolicitaConfiguracionListaUsuarioWorkflowRepository
    {
        private readonly IDapperCrudEngine _dapperCrudEngine;

        public SolicitaConfiguracionListaUsuarioWorkflowRepository(IDapperCrudEngine dapperCrudEngine)
        {
            _dapperCrudEngine = dapperCrudEngine;
        }

        /// <inheritdoc />
        public async Task<AppResponses<configuracionUsuarioDTO?>> SolicitaConfiguracionListaUsuarioWorkflowAsync(
            int idUsuarioWorkflow,
            string defaultDbAlias)
        {
            if (idUsuarioWorkflow <= 0)
            {
                return ErrorResponse("idUsuarioWorkflow", "idUsuarioWorkflow requerido");
            }

            if (string.IsNullOrWhiteSpace(defaultDbAlias))
            {
                return ErrorResponse("defaultDbAlias", "defaultDbAlias requerido");
            }

            try
            {
                var queryOptions = new QueryOptions
                {
                    TableName = "configuracion_usuario",
                    Filters = new Dictionary<string, object>
                    {
                        ["Usuario_Workflow_idU_suario"] = idUsuarioWorkflow
                    },
                    OrderByFields =
                    [
                        new OrderByField
                        {
                            Column = "id_config",
                            Direction = "DESC"
                        }
                    ],
                    Limit = 1,
                    DefaultAlias = defaultDbAlias.Trim()
                };

                var queryResult = await _dapperCrudEngine.GetAllAsync<configuracionUsuarioDTO>(queryOptions);
                if (queryResult == null)
                {
                    return ErrorResponse(
                        "SolicitaConfiguracionListaUsuarioWorkflowRepository",
                        "Sin respuesta de base de datos",
                        "Consulta");
                }

                if (!queryResult.Success)
                {
                    return ErrorResponse(
                        "SolicitaConfiguracionListaUsuarioWorkflowRepository",
                        string.IsNullOrWhiteSpace(queryResult.Message)
                            ? "Error consultando configuracion_usuario"
                            : queryResult.Message,
                        "Consulta");
                }

                var data = queryResult.Data?.FirstOrDefault();
                if (data == null)
                {
                    return new AppResponses<configuracionUsuarioDTO?>
                    {
                        success = true,
                        message = "Sin resultados",
                        data = null,
                        errors = []
                    };
                }

                return new AppResponses<configuracionUsuarioDTO?>
                {
                    success = true,
                    message = "YES",
                    data = data,
                    errors = []
                };
            }
            catch (Exception ex)
            {
                return ErrorResponse(
                    "SolicitaConfiguracionListaUsuarioWorkflowRepository",
                    "Error consultando configuracion_usuario: " + ex.Message,
                    "Exception");
            }
        }

        private static AppResponses<configuracionUsuarioDTO?> ErrorResponse(string field, string message, string type = "Solicitud")
        {
            return new AppResponses<configuracionUsuarioDTO?>
            {
                success = false,
                message = message,
                data = null,
                errors =
                [
                    new AppError
                    {
                        Type = type,
                        Field = field,
                        Message = message
                    }
                ]
            };
        }
    }
}
