using MiApp.DTOs.DTOs.Errors;
using MiApp.DTOs.DTOs.Radicacion.Tramite;
using MiApp.DTOs.DTOs.Utilidades;
using MiApp.Repository.DataAccess;

namespace MiApp.Repository.Repositorio.Radicador.Tramite
{
    public interface IRadicacionPendientesContadorRepository
    {
        Task<AppResponses<int>> SolicitaTotalPendientes(
            int idPlantilla,
            int idUsuarioRadicacion,
            string defaultDbAlias);
    }

    public sealed class RadicacionPendientesContadorRepository : IRadicacionPendientesContadorRepository
    {
        private readonly IDapperCrudEngine _dapperCrudEngine;

        public RadicacionPendientesContadorRepository(IDapperCrudEngine dapperCrudEngine)
        {
            _dapperCrudEngine = dapperCrudEngine;
        }

        public async Task<AppResponses<int>> SolicitaTotalPendientes(
            int idPlantilla,
            int idUsuarioRadicacion,
            string defaultDbAlias)
        {
            if (string.IsNullOrWhiteSpace(defaultDbAlias))
            {
                return Validation("defaultDbAlias", "DefaultDbAlias requerido");
            }

            try
            {
                var options = BuildQueryOptions(idPlantilla, idUsuarioRadicacion, defaultDbAlias);
                var result = await _dapperCrudEngine.GetAllAsync<RadicacionPendientesContadorDto>(options);
                if (!result.Success || result.Data == null)
                {
                    return Failure(
                        "RADICACION_CONTADOR_REPOSITORY_ERROR",
                        result.Message,
                        "No fue posible consultar el contador de radicados pendientes.",
                        "id_usuario_radicado");
                }

                var total = result.Data.FirstOrDefault()?.TotalPendientes ?? 0;
                return new AppResponses<int>
                {
                    success = true,
                    message = total > 0 ? "YES" : "Sin pendientes",
                    data = total < 0 ? 0 : total,
                    errors = []
                };
            }
            catch
            {
                return Failure(
                    "RADICACION_CONTADOR_REPOSITORY_ERROR",
                    "Error tecnico sanitizado",
                    "No fue posible consultar el contador de radicados pendientes.",
                    "id_usuario_radicado",
                    "Exception");
            }
        }

        private static QueryOptions BuildQueryOptions(
            int idPlantilla,
            int idUsuarioRadicacion,
            string defaultDbAlias)
        {
            return new QueryOptions
            {
                TableName = "ra_rad_estados_modulo_radicacion",
                RawSelect = "COUNT(*) AS TotalPendientes",
                RawConditions =
                [
                    "WHERE ra_rad_estados_modulo_radicacion.estado = @estado",
                    "AND ra_rad_estados_modulo_radicacion.id_usuario_radicado = @idUsuarioRadicacion",
                    "AND ra_rad_estados_modulo_radicacion.system_plantilla_radicado_id_Plantilla = @idPlantilla"
                ],
                RawParameters = new Dictionary<string, object>
                {
                    { "estado", 1 },
                    { "idUsuarioRadicacion", idUsuarioRadicacion },
                    { "idPlantilla", idPlantilla }
                },
                DefaultAlias = defaultDbAlias
            };
        }

        private static AppResponses<int> Validation(string field, string message)
        {
            return Failure(
                "RADICACION_CONTADOR_VALIDATION",
                message,
                message,
                field,
                "Validation");
        }

        private static AppResponses<int> Failure(
            string code,
            string message,
            string userMessage,
            string field,
            string type = "Repository")
        {
            return new AppResponses<int>
            {
                success = false,
                message = string.IsNullOrWhiteSpace(message) ? "Error al consultar contador de pendientes" : message,
                data = 0,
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
                || sanitized.Contains("password", StringComparison.OrdinalIgnoreCase)
                || sanitized.Contains("Bearer ", StringComparison.OrdinalIgnoreCase)
                || sanitized.Contains(" at ", StringComparison.OrdinalIgnoreCase))
            {
                return "Error sanitizado";
            }

            return sanitized;
        }
    }
}
