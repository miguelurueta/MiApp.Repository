using MiApp.DTOs.DTOs.Errors;
using MiApp.DTOs.DTOs.Utilidades;
using MiApp.Repository.DataAccess;

namespace MiApp.Repository.Repositorio.Radicador.Tramite
{
    public interface IEnviarRadicadoPendienteRepository
    {
        Task<AppResponses<EnviarRadicadoPendienteRegistroRow>> SolicitaRegistro(
            long idEstadoRadicado,
            string defaultDbAlias);

        Task<AppResponses<int>> EnviaPendiente(
            long idEstadoRadicado,
            int idPlantilla,
            int idUsuarioRadicador,
            string defaultDbAlias);
    }

    public sealed class EnviarRadicadoPendienteRepository : IEnviarRadicadoPendienteRepository
    {
        private readonly IDapperCrudEngine _dapperCrudEngine;

        public EnviarRadicadoPendienteRepository(IDapperCrudEngine dapperCrudEngine)
        {
            _dapperCrudEngine = dapperCrudEngine;
        }

        public async Task<AppResponses<EnviarRadicadoPendienteRegistroRow>> SolicitaRegistro(
            long idEstadoRadicado,
            string defaultDbAlias)
        {
            if (idEstadoRadicado <= 0)
            {
                return Failure<EnviarRadicadoPendienteRegistroRow>(
                    "RADICACION_ENVIAR_PENDIENTE_VALIDATION",
                    "IdEstadoRadicado requerido",
                    "El identificador del radicado es obligatorio.",
                    "idEstadoRadicado");
            }

            if (string.IsNullOrWhiteSpace(defaultDbAlias))
            {
                return Failure<EnviarRadicadoPendienteRegistroRow>(
                    "RADICACION_ENVIAR_PENDIENTE_VALIDATION",
                    "DefaultDbAlias requerido",
                    "No fue posible identificar la base de datos.",
                    "defaultDbAlias");
            }

            try
            {
                var result = await _dapperCrudEngine.GetAllAsync<EnviarRadicadoPendienteRegistroRow>(
                    BuildSelectOptions(idEstadoRadicado, defaultDbAlias));
                if (!result.Success || result.Data == null)
                {
                    return Failure<EnviarRadicadoPendienteRegistroRow>(
                        "RADICACION_ENVIAR_PENDIENTE_REPOSITORY_ERROR",
                        result.Message,
                        "No fue posible consultar el radicado.",
                        "idEstadoRadicado");
                }

                var row = result.Data.FirstOrDefault();
                if (row == null)
                {
                    return Failure<EnviarRadicadoPendienteRegistroRow>(
                        "RADICACION_ENVIAR_PENDIENTE_NOT_FOUND",
                        "Registro no encontrado",
                        "No se encontro el radicado solicitado.",
                        "idEstadoRadicado");
                }

                return new AppResponses<EnviarRadicadoPendienteRegistroRow>
                {
                    success = true,
                    message = "OK",
                    data = row,
                    errors = []
                };
            }
            catch
            {
                return Failure<EnviarRadicadoPendienteRegistroRow>(
                    "RADICACION_ENVIAR_PENDIENTE_REPOSITORY_ERROR",
                    "Error tecnico sanitizado",
                    "No fue posible consultar el radicado.",
                    "idEstadoRadicado",
                    "Exception");
            }
        }

        public async Task<AppResponses<int>> EnviaPendiente(
            long idEstadoRadicado,
            int idPlantilla,
            int idUsuarioRadicador,
            string defaultDbAlias)
        {
            if (idEstadoRadicado <= 0 || idPlantilla <= 0 || idUsuarioRadicador <= 0)
            {
                return Failure<int>(
                    "RADICACION_ENVIAR_PENDIENTE_VALIDATION",
                    "Parametros requeridos",
                    "No fue posible validar el radicado para enviar a pendiente.",
                    "idEstadoRadicado");
            }

            if (string.IsNullOrWhiteSpace(defaultDbAlias))
            {
                return Failure<int>(
                    "RADICACION_ENVIAR_PENDIENTE_VALIDATION",
                    "DefaultDbAlias requerido",
                    "No fue posible identificar la base de datos.",
                    "defaultDbAlias");
            }

            try
            {
                var result = await _dapperCrudEngine.UpdateDynamicWithValidationAsync(
                    BuildUpdateOptions(idEstadoRadicado, idPlantilla, idUsuarioRadicador, defaultDbAlias),
                    nameof(EnviaPendiente));
                if (!result.Success)
                {
                    return Failure<int>(
                        "RADICACION_ENVIAR_PENDIENTE_REPOSITORY_ERROR",
                        result.Message,
                        "No fue posible enviar el radicado a pendiente.",
                        "idEstadoRadicado");
                }

                return new AppResponses<int>
                {
                    success = true,
                    message = result.TotalRecords.GetValueOrDefault(0) == 1 ? "OK" : "Sin filas actualizadas",
                    data = result.TotalRecords.GetValueOrDefault(0),
                    errors = []
                };
            }
            catch
            {
                return Failure<int>(
                    "RADICACION_ENVIAR_PENDIENTE_REPOSITORY_ERROR",
                    "Error tecnico sanitizado",
                    "No fue posible enviar el radicado a pendiente.",
                    "idEstadoRadicado",
                    "Exception");
            }
        }

        private static QueryOptions BuildSelectOptions(long idEstadoRadicado, string defaultDbAlias)
        {
            return new QueryOptions
            {
                TableName = "ra_rad_estados_modulo_radicacion",
                RawSelect = string.Join(", ", new[]
                {
                    "id_estado_radicado AS IdEstadoRadicado",
                    "consecutivo_radicado AS ConsecutivoRadicado",
                    "estado AS Estado",
                    "id_usuario_radicado AS IdUsuarioRadicador",
                    "system_plantilla_radicado_id_Plantilla AS IdPlantilla"
                }),
                Filters = new Dictionary<string, object>
                {
                    { "id_estado_radicado", idEstadoRadicado }
                },
                Limit = 1,
                DefaultAlias = defaultDbAlias
            };
        }

        private static QueryOptions BuildUpdateOptions(
            long idEstadoRadicado,
            int idPlantilla,
            int idUsuarioRadicador,
            string defaultDbAlias)
        {
            return new QueryOptions
            {
                TableName = "ra_rad_estados_modulo_radicacion",
                Filters = new Dictionary<string, object>
                {
                    { "id_estado_radicado", idEstadoRadicado },
                    { "estado", 0 },
                    { "id_usuario_radicado", idUsuarioRadicador },
                    { "system_plantilla_radicado_id_Plantilla", idPlantilla }
                },
                UpdateValues = new Dictionary<string, object?>
                {
                    { "estado", 1 }
                },
                ReglasValidacionCampo = new Dictionary<string, object>
                {
                    { "estado", 1 }
                },
                CampoParameterRegla =
                [
                    new CampoParameterRegla
                    {
                        Nombre = "estado",
                        CampoTipo = new CampoTipo
                        {
                            Tipo = "int",
                            EsUnico = false
                        }
                    }
                ],
                UseValidateCampos = false,
                DefaultAlias = defaultDbAlias
            };
        }

        private static AppResponses<T> Failure<T>(
            string code,
            string message,
            string userMessage,
            string field,
            string type = "Repository")
        {
            return new AppResponses<T>
            {
                success = false,
                message = Sanitize(message),
                data = default!,
                errors =
                [
                    new AppError
                    {
                        Field = field,
                        Message = Sanitize(message),
                        Type = type,
                        Code = code,
                        UserMessage = userMessage
                    }
                ]
            };
        }

        private static string Sanitize(string? value)
        {
            if (string.IsNullOrWhiteSpace(value))
            {
                return "Error sanitizado";
            }

            var sanitized = value.Replace("\r", " ").Replace("\n", " ");
            if (sanitized.Contains("SELECT", StringComparison.OrdinalIgnoreCase)
                || sanitized.Contains("UPDATE", StringComparison.OrdinalIgnoreCase)
                || sanitized.Contains("password", StringComparison.OrdinalIgnoreCase)
                || sanitized.Contains("Bearer ", StringComparison.OrdinalIgnoreCase)
                || sanitized.Contains(" at ", StringComparison.OrdinalIgnoreCase))
            {
                return "Error sanitizado";
            }

            return sanitized;
        }
    }

    public sealed class EnviarRadicadoPendienteRegistroRow
    {
        public long IdEstadoRadicado { get; set; }
        public string? ConsecutivoRadicado { get; set; }
        public int Estado { get; set; }
        public int IdUsuarioRadicador { get; set; }
        public int IdPlantilla { get; set; }
    }
}
