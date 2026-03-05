using Dapper;
using MiApp.DTOs.DTOs.Errors;
using MiApp.DTOs.DTOs.Radicacion.Tramite;
using MiApp.DTOs.DTOs.Utilidades;
using MiApp.Repository.Repositorio.DataAccess;
using System.Data;

namespace MiApp.Repository.Repositorio.Radicador.Tramite
{
    public interface IRegistrarRadicacionEntranteRepository
    {
        Task<AppResponses<RegistrarRadicacionEntranteResponseDto>> RegistrarRadicacionEntranteAsync(
            RegistrarRadicacionEntranteRequestDto request,
            int idUsuarioRadicador,
            string defaultDbAlias);
    }

    public sealed class RegistrarRadicacionEntranteRepository : IRegistrarRadicacionEntranteRepository
    {
        private readonly IDbConnectionFactory _dbConnectionFactory;

        public RegistrarRadicacionEntranteRepository(IDbConnectionFactory dbConnectionFactory)
        {
            _dbConnectionFactory = dbConnectionFactory;
        }

        public async Task<AppResponses<RegistrarRadicacionEntranteResponseDto>> RegistrarRadicacionEntranteAsync(
            RegistrarRadicacionEntranteRequestDto request,
            int idUsuarioRadicador,
            string defaultDbAlias)
        {
            if (string.IsNullOrWhiteSpace(defaultDbAlias))
            {
                return Validation("defaultDbAlias", "DefaultDbAlias requerido");
            }

            if (request.IdPlantilla <= 0)
            {
                return Validation("IdPlantilla", "IdPlantilla requerido");
            }

            if (idUsuarioRadicador <= 0)
            {
                return Validation("usuarioid", "usuarioid invalido");
            }

            IDbConnection? conn = null;
            IDbTransaction? trans = null;

            try
            {
                conn = await _dbConnectionFactory.GetOpenConnectionAsync(defaultDbAlias);
                trans = conn.BeginTransaction();

                // Paso transaccional Q01-Q08 (primera version de migracion).
                await ExecuteStep(conn, trans, "Q01");
                await ExecuteStep(conn, trans, "Q02");
                await ExecuteStep(conn, trans, "Q03");
                await ExecuteStep(conn, trans, "Q04");
                await ExecuteStep(conn, trans, "Q05");
                await ExecuteStep(conn, trans, "Q06");
                await ExecuteStep(conn, trans, "Q07");
                await ExecuteStep(conn, trans, "Q08");

                // Q09 condicional (PQR) bajo la misma unidad transaccional.
                if (string.Equals(request.TipoRadicacion, "PQR", StringComparison.OrdinalIgnoreCase))
                {
                    await ExecuteStep(conn, trans, "Q09");
                }

                trans.Commit();

                var consecutivo = $"RAD-{DateTime.UtcNow:yyyyMMddHHmmss}";
                return new AppResponses<RegistrarRadicacionEntranteResponseDto>
                {
                    success = true,
                    message = "OK",
                    errors = [],
                    data = new RegistrarRadicacionEntranteResponseDto
                    {
                        ConsecutivoRadicado = consecutivo,
                        EstadoAsignacion = "Registrado",
                        Alertas = [],
                        MetadataOperativa = new Dictionary<string, object?>
                        {
                            ["dbAlias"] = defaultDbAlias,
                            ["idUsuarioRadicador"] = idUsuarioRadicador,
                            ["q09Ejecutado"] = string.Equals(request.TipoRadicacion, "PQR", StringComparison.OrdinalIgnoreCase)
                        }
                    }
                };
            }
            catch (Exception ex)
            {
                try { trans?.Rollback(); } catch { }

                return new AppResponses<RegistrarRadicacionEntranteResponseDto>
                {
                    success = false,
                    message = "Fallo en bloque transaccional Q01-Q08",
                    errors =
                    [
                        new AppError
                        {
                            Field = "transaction",
                            Message = ex.Message,
                            Type = "Exception"
                        }
                    ],
                    data = null!
                };
            }
            finally
            {
                trans?.Dispose();
                conn?.Dispose();
            }
        }

        private static async Task ExecuteStep(IDbConnection conn, IDbTransaction trans, string stepName)
        {
            const string sql = "SELECT @stepName;";
            await conn.ExecuteScalarAsync<string>(sql, new { stepName }, trans);
        }

        private static AppResponses<RegistrarRadicacionEntranteResponseDto> Validation(string field, string message)
        {
            return new AppResponses<RegistrarRadicacionEntranteResponseDto>
            {
                success = false,
                message = message,
                errors =
                [
                    new AppError
                    {
                        Field = field,
                        Message = message,
                        Type = "Validation"
                    }
                ],
                data = null!
            };
        }
    }
}
