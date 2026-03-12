using MiApp.DTOs.DTOs.Errors;
using MiApp.DTOs.DTOs.Utilidades;
using MiApp.Models.Models.Radicacion.Configuracion;
using MiApp.Repository.DataAccess;

namespace MiApp.Repository.Repositorio.Radicador.Configuracion
{
    /// <summary>
    /// Repositorio de consulta para la configuración de plantilla de radicación.
    /// </summary>
    public interface IConfiguracionPlantillaRepository
    {
        /// <summary>
        /// Consulta la configuración de una plantilla por id de plantilla y tipo de radicación.
        /// </summary>
        /// <param name="idPlantilla">Id de plantilla de radicación.</param>
        /// <param name="tipoRadicacionPlantilla">Tipo de radicación de la plantilla.</param>
        /// <param name="defaultDbAlias">Alias de base de datos.</param>
        /// <returns>
        /// AppResponses con la configuración encontrada; cuando no hay registros retorna success=true, data=null y message="Sin resultados".
        /// En caso de excepción retorna success=false con error técnico.
        /// </returns>
        Task<AppResponses<RaRadConfigPlantillaRadicacion?>> SolicitaConfiguracionPlantillaAsync(
            int idPlantilla,
            int tipoRadicacionPlantilla,
            string defaultDbAlias);
    }

    public sealed class ConfiguracionPlantillaRepository : IConfiguracionPlantillaRepository
    {
        private readonly IDapperCrudEngine _dapperCrudEngine;

        public ConfiguracionPlantillaRepository(IDapperCrudEngine dapperCrudEngine)
        {
            _dapperCrudEngine = dapperCrudEngine;
        }

        /// <inheritdoc />
        public async Task<AppResponses<RaRadConfigPlantillaRadicacion?>> SolicitaConfiguracionPlantillaAsync(
            int idPlantilla,
            int tipoRadicacionPlantilla,
            string defaultDbAlias)
        {
            if (idPlantilla <= 0)
            {
                return Validation("idPlantilla", "idPlantilla requerido");
            }

            if (tipoRadicacionPlantilla <= 0)
            {
                return Validation("tipoRadicacionPlantilla", "tipoRadicacionPlantilla requerido");
            }

            if (string.IsNullOrWhiteSpace(defaultDbAlias))
            {
                return Validation("defaultDbAlias", "DefaultDbAlias requerido");
            }

            try
            {
                var options = new QueryOptions
                {
                    TableName = "ra_rad_config_plantilla_radicacion",
                    Columns =
                    [
                        "id_rad_config_plantilla_radicacion",
                        "system_plantilla_radicado_id_Plantilla",
                        "Tipo_radicacion_plantilla",
                        "Descripcion_tipo_radicacion",
                        "util_notificacion_remitente",
                        "util_notificacion_destinatario",
                        "util_valida_restriccion_radicacion"
                    ],
                    Filters = new Dictionary<string, object>
                    {
                        ["system_plantilla_radicado_id_Plantilla"] = idPlantilla,
                        ["Tipo_radicacion_plantilla"] = tipoRadicacionPlantilla
                    },
                    OrderByFields =
                    [
                        new OrderByField
                        {
                            Column = "id_rad_config_plantilla_radicacion",
                            Direction = "DESC"
                        }
                    ],
                    Limit = 1,
                    DefaultAlias = defaultDbAlias
                };

                var result = await _dapperCrudEngine.GetAllAsync<RaRadConfigPlantillaRadicacion>(options);

                if (result == null || !result.Success)
                {
                    return new AppResponses<RaRadConfigPlantillaRadicacion?>
                    {
                        success = false,
                        message = "Error al consultar configuración de plantilla",
                        data = null,
                        errors =
                        [
                            new AppError
                            {
                                Type = "Repository",
                                Field = "SolicitaConfiguracionPlantillaAsync",
                                Message = result?.Message ?? "Respuesta nula del motor Dapper"
                            }
                        ]
                    };
                }

                var row = result.Data?.FirstOrDefault();
                if (row == null)
                {
                    return new AppResponses<RaRadConfigPlantillaRadicacion?>
                    {
                        success = true,
                        message = "Sin resultados",
                        data = null,
                        errors = []
                    };
                }

                return new AppResponses<RaRadConfigPlantillaRadicacion?>
                {
                    success = true,
                    message = "OK",
                    data = row,
                    errors = []
                };
            }
            catch (Exception ex)
            {
                return new AppResponses<RaRadConfigPlantillaRadicacion?>
                {
                    success = false,
                    message = "Error al consultar configuración de plantilla",
                    data = null,
                    errors =
                    [
                        new AppError
                        {
                            Type = "Exception",
                            Field = "SolicitaConfiguracionPlantillaAsync",
                            Message = ex.Message
                        }
                    ]
                };
            }
        }

        private static AppResponses<RaRadConfigPlantillaRadicacion?> Validation(string field, string message)
        {
            return new AppResponses<RaRadConfigPlantillaRadicacion?>
            {
                success = false,
                message = message,
                data = null,
                errors =
                [
                    new AppError
                    {
                        Type = "Validation",
                        Field = field,
                        Message = message
                    }
                ]
            };
        }
    }
}
