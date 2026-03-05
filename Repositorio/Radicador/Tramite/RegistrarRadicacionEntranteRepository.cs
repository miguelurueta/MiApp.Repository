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

                var secuencia = await ExecuteQ01LockConsecutivoAsync(conn, trans, request.IdPlantilla);
                var nuevoConsecutivo = secuencia.ConsecutivoRad + 1;
                var nuevoConsecutivoCodBarra = secuencia.ConsecutivoCodBarra + 1;

                await ExecuteQ02UpdateConsecutivoAsync(conn, trans, request.IdPlantilla, nuevoConsecutivo, nuevoConsecutivoCodBarra);
                var idRadicadoPlantilla = await ExecuteQ03InsertPlantillaAsync(conn, trans, request, idUsuarioRadicador, nuevoConsecutivo, nuevoConsecutivoCodBarra);
                await ExecuteQ04InsertRelacionesAsync(conn, trans, request, idRadicadoPlantilla, nuevoConsecutivo);
                await ExecuteQ05InsertRegistroGeneralAsync(conn, trans, request.IdPlantilla, idRadicadoPlantilla, nuevoConsecutivo, nuevoConsecutivoCodBarra);
                var idRespuesta = await ExecuteQ06InsertSolicitudRespuestaAsync(conn, trans, request, idUsuarioRadicador, idRadicadoPlantilla);
                await ExecuteQ07InsertLogRespuestaAsync(conn, trans, idRespuesta, idUsuarioRadicador);
                await ExecuteQ08InsertEstadoInicialAsync(conn, trans, request, idUsuarioRadicador, idRadicadoPlantilla, nuevoConsecutivo);

                if (string.Equals(request.TipoRadicacion, "PQR", StringComparison.OrdinalIgnoreCase))
                {
                    await ExecuteQ09InsertPqrAsync(conn, trans, request, idUsuarioRadicador, idRadicadoPlantilla, nuevoConsecutivo);
                }

                trans.Commit();

                var consecutivo = $"RAD-{nuevoConsecutivo}";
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

        private static async Task<(int ConsecutivoRad, int ConsecutivoCodBarra)> ExecuteQ01LockConsecutivoAsync(
            IDbConnection conn,
            IDbTransaction trans,
            int idPlantilla)
        {
            const string sqlConsecutivoRad = """
                /* Q01 */
                SELECT Consecutivo_Rad
                FROM system_plantilla_radicado
                WHERE id_plantilla = @idPlantilla
                FOR UPDATE;
                """;

            const string sqlConsecutivoCodBarra = """
                /* Q01 */
                SELECT Consecutivo_CodBarra
                FROM system_plantilla_radicado
                WHERE id_plantilla = @idPlantilla
                FOR UPDATE;
                """;

            var consecutivoRad = await conn.ExecuteScalarAsync<int?>(sqlConsecutivoRad, new { idPlantilla }, trans) ?? 0;
            var consecutivoCodBarra = await conn.ExecuteScalarAsync<int?>(sqlConsecutivoCodBarra, new { idPlantilla }, trans) ?? 0;
            return (consecutivoRad, consecutivoCodBarra);
        }

        private static async Task ExecuteQ02UpdateConsecutivoAsync(
            IDbConnection conn,
            IDbTransaction trans,
            int idPlantilla,
            int consecutivoRad,
            int consecutivoCodBarra)
        {
            const string sql = """
                /* Q02 */
                UPDATE system_plantilla_radicado
                SET Consecutivo_Rad = @consecutivoRad,
                    Consecutivo_CodBarra = @consecutivoCodBarra
                WHERE id_plantilla = @idPlantilla;
                """;

            await conn.ExecuteAsync(sql, new { idPlantilla, consecutivoRad, consecutivoCodBarra }, trans);
        }

        private static async Task<int> ExecuteQ03InsertPlantillaAsync(
            IDbConnection conn,
            IDbTransaction trans,
            RegistrarRadicacionEntranteRequestDto request,
            int idUsuarioRadicador,
            int consecutivoRad,
            int consecutivoCodBarra)
        {
            var tablaPlantilla = ResolvePlantillaTable(request.IdPlantilla);
            var sql = $"""
                /* Q03 */
                INSERT INTO {tablaPlantilla}
                    (id_plantilla, consecutivo_rad, consecutivo_codbarra, asunto, remitente, tipo_radicacion, usuario_radicador, fecha_registro_utc)
                VALUES
                    (@idPlantilla, @consecutivoRad, @consecutivoCodBarra, @asunto, @remitente, @tipoRadicacion, @idUsuarioRadicador, UTC_TIMESTAMP());
                SELECT LAST_INSERT_ID();
                """;

            var id = await conn.ExecuteScalarAsync<int?>(sql, new
            {
                idPlantilla = request.IdPlantilla,
                consecutivoRad,
                consecutivoCodBarra,
                asunto = request.Asunto,
                remitente = request.Remitente,
                tipoRadicacion = request.TipoRadicacion,
                idUsuarioRadicador
            }, trans);

            return id ?? 0;
        }

        private static async Task ExecuteQ04InsertRelacionesAsync(
            IDbConnection conn,
            IDbTransaction trans,
            RegistrarRadicacionEntranteRequestDto request,
            int idRadicadoPlantilla,
            int consecutivoPadre)
        {
            if (!request.EsRelacionado || request.RadicadosRelacionados.Count == 0)
            {
                return;
            }

            const string sql = """
                /* Q04 */
                INSERT INTO ra_entr_relacion_radicados
                    (id_plantilla_padre, id_radicado_plantilla, consecutivo_padre, consecutivo_relacionado)
                VALUES
                    (@idPlantillaPadre, @idRadicadoPlantilla, @consecutivoPadre, @consecutivoRelacionado);
                """;

            foreach (var consecutivoRelacionado in request.RadicadosRelacionados.Where(v => v > 0).Distinct())
            {
                await conn.ExecuteAsync(sql, new
                {
                    idPlantillaPadre = request.IdPlantilla,
                    idRadicadoPlantilla,
                    consecutivoPadre,
                    consecutivoRelacionado
                }, trans);
            }
        }

        private static async Task ExecuteQ05InsertRegistroGeneralAsync(
            IDbConnection conn,
            IDbTransaction trans,
            int idPlantilla,
            int idRadicadoPlantilla,
            int consecutivo,
            int consecutivoCodBarra)
        {
            const string sql = """
                /* Q05 */
                INSERT INTO ra_registro_general_radicacion
                    (system_plantilla_radicado_id_plantilla, id_radicado_plantilla, nombre_plantilla, consecutivo, codbarra, flag_flow)
                VALUES
                    (@idPlantilla, @idRadicadoPlantilla, @nombrePlantilla, @consecutivo, @consecutivoCodBarra, @flagFlow);
                """;

            await conn.ExecuteAsync(sql, new
            {
                idPlantilla,
                idRadicadoPlantilla,
                nombrePlantilla = $"plantilla_{idPlantilla}",
                consecutivo,
                consecutivoCodBarra,
                flagFlow = 1
            }, trans);
        }

        private static async Task<int> ExecuteQ06InsertSolicitudRespuestaAsync(
            IDbConnection conn,
            IDbTransaction trans,
            RegistrarRadicacionEntranteRequestDto request,
            int idUsuarioRadicador,
            int idRadicadoPlantilla)
        {
            const string sql = """
                /* Q06 */
                INSERT INTO ra_respuesta_radicado
                    (id_radicado_plantilla, id_usuario_responsable, asunto, tipo_radicacion, fecha_registro_utc)
                VALUES
                    (@idRadicadoPlantilla, @idUsuarioRadicador, @asunto, @tipoRadicacion, UTC_TIMESTAMP());
                SELECT LAST_INSERT_ID();
                """;

            var id = await conn.ExecuteScalarAsync<int?>(sql, new
            {
                idRadicadoPlantilla,
                idUsuarioRadicador,
                asunto = request.Asunto,
                tipoRadicacion = request.TipoRadicacion
            }, trans);

            return id ?? 0;
        }

        private static async Task ExecuteQ07InsertLogRespuestaAsync(
            IDbConnection conn,
            IDbTransaction trans,
            int idRespuesta,
            int idUsuarioRadicador)
        {
            const string sql = """
                /* Q07 */
                INSERT INTO ra_log_respuesta_radicado
                    (id_respuesta, id_usuario, desc_operacion, fecha_operacion_utc)
                VALUES
                    (@idRespuesta, @idUsuarioRadicador, @descOperacion, UTC_TIMESTAMP());
                """;

            await conn.ExecuteAsync(sql, new
            {
                idRespuesta,
                idUsuarioRadicador,
                descOperacion = "Registro inicial de respuesta"
            }, trans);
        }

        private static async Task ExecuteQ08InsertEstadoInicialAsync(
            IDbConnection conn,
            IDbTransaction trans,
            RegistrarRadicacionEntranteRequestDto request,
            int idUsuarioRadicador,
            int idRadicadoPlantilla,
            int consecutivo)
        {
            const string sql = """
                /* Q08 */
                INSERT INTO ra_rad_estados_modulo_radicacion
                    (id_plantilla, id_radicado_plantilla, consecutivo, fecha_registro_utc, estado, id_usuario)
                VALUES
                    (@idPlantilla, @idRadicadoPlantilla, @consecutivo, UTC_TIMESTAMP(), @estado, @idUsuarioRadicador);
                """;

            await conn.ExecuteAsync(sql, new
            {
                idPlantilla = request.IdPlantilla,
                idRadicadoPlantilla,
                consecutivo,
                estado = "Registrado",
                idUsuarioRadicador
            }, trans);
        }

        private static async Task ExecuteQ09InsertPqrAsync(
            IDbConnection conn,
            IDbTransaction trans,
            RegistrarRadicacionEntranteRequestDto request,
            int idUsuarioRadicador,
            int idRadicadoPlantilla,
            int consecutivo)
        {
            const string sql = """
                /* Q09 */
                INSERT INTO ra_registro_pqr
                    (id_radicado_plantilla, consecutivo, remitente, asunto, id_usuario_workflow, fecha_registro_utc)
                VALUES
                    (@idRadicadoPlantilla, @consecutivo, @remitente, @asunto, @idUsuarioRadicador, UTC_TIMESTAMP());
                """;

            await conn.ExecuteAsync(sql, new
            {
                idRadicadoPlantilla,
                consecutivo,
                remitente = request.Remitente,
                asunto = request.Asunto,
                idUsuarioRadicador
            }, trans);
        }

        private static string ResolvePlantillaTable(int idPlantilla)
        {
            var allowedTables = new Dictionary<int, string>
            {
                [100] = "ra_plantilla_100"
            };

            if (!allowedTables.TryGetValue(idPlantilla, out var table))
            {
                throw new InvalidOperationException($"No existe tabla de plantilla permitida para idPlantilla={idPlantilla}.");
            }

            return table;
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
