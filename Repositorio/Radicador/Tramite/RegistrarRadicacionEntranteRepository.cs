using Dapper;
using MiApp.DTOs.DTOs.Errors;
using MiApp.DTOs.DTOs.Radicacion.Tramite;
using MiApp.DTOs.DTOs.Utilidades;
using MiApp.Models.Models.GestorDocumental.Common.Audit;
using MiApp.Models.Models.Radicacion.PlantillaRadicado;
using MiApp.Models.Models.Radicacion.TipoTramite;
using MiApp.Repository.Repositorio.DataAccess;
using System.Data;
using System.Text.RegularExpressions;

namespace MiApp.Repository.Repositorio.Radicador.Tramite
{
    public interface IRegistrarRadicacionEntranteRepository
    {
        Task<AppResponses<RegistrarRadicacionEntranteResponseDto>> RegistrarRadicacionEntranteAsync(
            RegistrarRadicacionEntranteRequestDto request,
            int idUsuarioRadicador,
            int idUsuarioGestion,
            string defaultDbAlias,
            string ipUsuario,
            int tipoModuloRadicacion,
            string moduloRegistro,
            SystemPlantillaRadicado estructuraPlantilla,
            IReadOnlyCollection<DetallePlantillaRadicado> camposDinamicosPlantilla,
            ParametrosRadicadosDto parametrosBackendResult,
            TipoDocEntrante citaEstructuraTipoDoEntrante);
    }

    public sealed class RegistrarRadicacionEntranteRepository : IRegistrarRadicacionEntranteRepository
    {
        private readonly IDbConnectionFactory _dbConnectionFactory;
        private readonly IRegistroPlantillaBuilder _registroPlantillaBuilder;
        private readonly IRegistroGeneralBuilder _registroGeneralBuilder;
        private readonly IRegistroSolicitudRespuestaBuilder _registroSolicitudRespuestaBuilder;
        private readonly IRegistroLogRespuestalBuilder _registroLogRespuestalBuilder;
        private readonly IRegistroEstadoIniciallBuilder _registroEstadoIniciallBuilder;
        private readonly IRegistroRadicacionPolicyService _registroRadicacionPolicyService;

        public RegistrarRadicacionEntranteRepository(IDbConnectionFactory dbConnectionFactory)
            : this(
                dbConnectionFactory,
                new RegistroPlantillaBuilder(),
                new RegistroGeneralBuilder(),
                new RegistroSolicitudRespuestaBuilder(),
                new RegistroLogRespuestalBuilder(),
                new RegistroEstadoIniciallBuilder(),
                new RegistroRadicacionPolicyService())
        {
        }

        public RegistrarRadicacionEntranteRepository(
            IDbConnectionFactory dbConnectionFactory,
            IRegistroPlantillaBuilder registroPlantillaBuilder,
            IRegistroGeneralBuilder registroGeneralBuilder,
            IRegistroSolicitudRespuestaBuilder registroSolicitudRespuestaBuilder,
            IRegistroLogRespuestalBuilder registroLogRespuestalBuilder,
            IRegistroEstadoIniciallBuilder registroEstadoIniciallBuilder,
            IRegistroRadicacionPolicyService registroRadicacionPolicyService)
        {
            _dbConnectionFactory = dbConnectionFactory;
            _registroPlantillaBuilder = registroPlantillaBuilder;
            _registroGeneralBuilder = registroGeneralBuilder;
            _registroSolicitudRespuestaBuilder = registroSolicitudRespuestaBuilder;
            _registroLogRespuestalBuilder = registroLogRespuestalBuilder;
            _registroEstadoIniciallBuilder = registroEstadoIniciallBuilder;
            _registroRadicacionPolicyService = registroRadicacionPolicyService;
        }

        public async Task<AppResponses<RegistrarRadicacionEntranteResponseDto>> RegistrarRadicacionEntranteAsync(
            RegistrarRadicacionEntranteRequestDto request,
            int idUsuarioRadicador,
            int idUsuarioGestion,
            string defaultDbAlias,
            string ipUsuario,
            int tipoModuloRadicacion,
            string moduloRegistro,
            SystemPlantillaRadicado estructuraPlantilla,
            IReadOnlyCollection<DetallePlantillaRadicado> camposDinamicosPlantilla,
            ParametrosRadicadosDto parametrosBackendResult,
            TipoDocEntrante citaEstructuraTipoDoEntrante)
        {
            if (string.IsNullOrWhiteSpace(defaultDbAlias))
            {
                return Validation("defaultDbAlias", "DefaultDbAlias requerido");
            }

            if (request == null)
            {
                return Validation("request", "Request requerido");
            }

            if (request.IdPlantilla <= 0)
            {
                return Validation("IdPlantilla", "IdPlantilla requerido");
            }

            if (idUsuarioRadicador <= 0)
            {
                return Validation("usuarioid", "usuarioid invalido");
            }
            if (idUsuarioGestion <= 0)
            {
                return Validation("idUsuarioGestion", "idUsuarioGestion invalido");
            }
            if (string.IsNullOrWhiteSpace(ipUsuario))
            {
                ipUsuario = "#IP no disponible";
            }
            if (string.IsNullOrWhiteSpace(moduloRegistro))
            {
                moduloRegistro = AuditModuleCatalog.Radicacion;
            }
            if (tipoModuloRadicacion <= 0)
            {
                tipoModuloRadicacion = 1;
            }

            if (estructuraPlantilla == null)
            {
                return Validation("estructuraPlantilla", "EstructuraPlantilla requerida");
            }
            if (parametrosBackendResult == null)
            {
                return Validation("parametrosBackendResult", "ParametrosBackendResult requeridos");
            }
            if (citaEstructuraTipoDoEntrante == null)
            {
                return Validation("citaEstructuraTipoDoEntrante", "CitaEstructuraTipoDoEntrante requerida");
            }

            IDbConnection? conn = null;
            IDbTransaction? trans = null;
            var qEnEjecucion = "Q00";

            try
            {
                var nombreTablaPlantilla = ResolvePlantillaTableName(estructuraPlantilla.Nombre_Plantilla_Radicado);
                async Task ExecuteQAsync(string q, Func<Task> action)
                {
                    qEnEjecucion = q;
                    try
                    {
                        await action();
                    }
                    catch (Exception ex)
                    {
                        throw new InvalidOperationException($"{q} fallo: {ex.Message}", ex);
                    }
                }

                async Task<T> ExecuteQWithResultAsync<T>(string q, Func<Task<T>> action)
                {
                    qEnEjecucion = q;
                    try
                    {
                        return await action();
                    }
                    catch (Exception ex)
                    {
                        throw new InvalidOperationException($"{q} fallo: {ex.Message}", ex);
                    }
                }

                conn = await _dbConnectionFactory.GetOpenConnectionAsync(defaultDbAlias);
                trans = conn.BeginTransaction();

                var secuencia = await ExecuteQWithResultAsync("Q01", () => ExecuteQ01LockConsecutivoAsync(conn, trans, request.IdPlantilla));
                var nuevoConsecutivo = secuencia.ConsecutivoRad + 1;
                var nuevoConsecutivoCodBarra = secuencia.ConsecutivoCodBarra + 1;
                var idAreaRadicado = ResolveIdAreaRemitDestInterno(request, parametrosBackendResult);
                var consecutivoRadicadoTexto = SolicitaCuerpoRadicado(idAreaRadicado, request.IdPlantilla, nuevoConsecutivo.ToString());
                var consecutivoCodBarraTexto = SolicitaCuerpoRadicado(idAreaRadicado, request.IdPlantilla, nuevoConsecutivoCodBarra.ToString());
                request.tipoModuloRadicacion = tipoModuloRadicacion;
                var decision = _registroRadicacionPolicyService.Evaluate(request, citaEstructuraTipoDoEntrante);

                await ExecuteQAsync("Q02", () => ExecuteQ02UpdateConsecutivoAsync(conn, trans, request.IdPlantilla, nuevoConsecutivo, nuevoConsecutivoCodBarra));
                var idRadicadoPlantilla = await ExecuteQWithResultAsync("Q03", () => ExecuteQ03InsertPlantillaAsync(
                    conn,
                    trans,
                    nombreTablaPlantilla,
                    request,
                    camposDinamicosPlantilla,
                    parametrosBackendResult,
                    idUsuarioRadicador,
                    consecutivoRadicadoTexto,
                    consecutivoCodBarraTexto));
                await ExecuteQAsync("Q04", () => ExecuteQ04InsertRelacionesAsync(conn, trans, request, idRadicadoPlantilla, nuevoConsecutivo));
                await ExecuteQAsync("Q05", () => ExecuteQ05InsertRegistroGeneralAsync(
                    conn,
                    trans,
                    request.IdPlantilla,
                    idRadicadoPlantilla,
                    nombreTablaPlantilla,
                    consecutivoRadicadoTexto,
                    consecutivoCodBarraTexto));
                var idRespuesta = 0;
                if (decision.EjecutaQ06Q07)
                {
                    idRespuesta = await ExecuteQWithResultAsync("Q06", () => ExecuteQ06InsertSolicitudRespuestaAsync(
                        conn,
                        trans,
                        request,
                        parametrosBackendResult,
                        idUsuarioRadicador,
                        idUsuarioGestion,
                        idRadicadoPlantilla,
                        consecutivoRadicadoTexto));
                    await ExecuteQAsync("Q07", () => ExecuteQ07InsertLogRespuestaAsync(
                        conn,
                        trans,
                        idRespuesta,
                        idUsuarioRadicador,
                        idUsuarioGestion,
                        ipUsuario,
                        moduloRegistro,
                        parametrosBackendResult.RemitDestInterno.Login_Usuario));
                }
                var idEstadoRadicado = 0;
                if (decision.EjecutaQ08)
                {
                    idEstadoRadicado = await ExecuteQWithResultAsync("Q08", () => ExecuteQ08InsertEstadoInicialAsync(
                        conn,
                        trans,
                        request,
                        parametrosBackendResult,
                        estructuraPlantilla,
                        idUsuarioRadicador,
                        idRadicadoPlantilla,
                        nuevoConsecutivo,
                        consecutivoRadicadoTexto));
                }

                if (decision.EjecutaQ09)
                {
                    await ExecuteQAsync("Q09", () => ExecuteQ09InsertPqrAsync(conn, trans, request, idUsuarioRadicador, idRadicadoPlantilla, nuevoConsecutivo));
                }

                trans.Commit();

                return new AppResponses<RegistrarRadicacionEntranteResponseDto>
                {
                    success = true,
                    message = "OK",
                    errors = [],
                    data = new RegistrarRadicacionEntranteResponseDto
                    {
                        ConsecutivoRadicado = consecutivoRadicadoTexto,
                        ReturnRegistraRadicacion = new ReturnRegistraRadicacionDto
                        {
                            ConsecutivoRadicado = consecutivoRadicadoTexto,
                            IdRadicado = idRadicadoPlantilla,
                            IdEstadoRadicado = idEstadoRadicado
                        },
                        EstadoAsignacion = "Registrado",
                        Alertas = [],
                        MetadataOperativa = new Dictionary<string, object?>
                        {
                            ["dbAlias"] = defaultDbAlias,
                            ["idUsuarioRadicador"] = idUsuarioRadicador,
                            ["idUsuarioGestion"] = idUsuarioGestion,
                            ["tipoModuloRadicacion"] = tipoModuloRadicacion,
                            ["moduloRegistro"] = moduloRegistro,
                            ["q09Ejecutado"] = decision.EjecutaQ09,
                            ["idRadicado"] = idRadicadoPlantilla,
                            ["idEstadoRadicado"] = idEstadoRadicado
                        }
                    }
                };
            }
            catch (Exception ex)
            {
                try { trans?.Rollback(); } catch { }
                var errorCode = $"RAD_TXN_{qEnEjecucion}";
                var errorContext = $"ctx[idPlantilla={request?.IdPlantilla ?? 0},idUsuarioGestion={idUsuarioGestion},q={qEnEjecucion}]";

                return new AppResponses<RegistrarRadicacionEntranteResponseDto>
                {
                    success = false,
                    message = $"Fallo transaccional {errorCode} {errorContext}",
                    errors =
                    [
                        new AppError
                        {
                            Field = errorCode,
                            Message = $"{errorContext}: {ex.Message}",
                            Type = "Technical"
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
        /// <summary>
        /// Retrieves and locks the current consecutive numbers for the specified plantilla within a database
        /// transaction.
        /// </summary>
        /// <remarks>The selected row is locked for update within the provided transaction to prevent
        /// concurrent modifications. This method should be called within an active transaction to ensure data
        /// consistency.</remarks>
        /// <param name="conn">The database connection to use for executing the query. Must be open and valid.</param>
        /// <param name="trans">The database transaction within which the query will be executed and the row will be locked.</param>
        /// <param name="idPlantilla">The identifier of the plantilla for which to retrieve and lock consecutive numbers.</param>
        /// <returns>A tuple containing the current values of ConsecutivoRad and ConsecutivoCodBarra for the specified plantilla.
        /// Returns (0, 0) if no matching record is found.</returns>
        /// <exception cref="InvalidOperationException">Thrown if an error occurs while executing the query or locking the record.</exception>
        private static async Task<(int ConsecutivoRad, int ConsecutivoCodBarra)> ExecuteQ01LockConsecutivoAsync(
            IDbConnection conn,
            IDbTransaction trans,
            int idPlantilla)
        {
            try
            {
                const string sql = """
                    /* Q01 */
                    SELECT
                        Consecutivo_Rad AS ConsecutivoRad,
                        Consecutivo_CodBarra AS ConsecutivoCodBarra
                    FROM system_plantilla_consecutivo_radicado
                    FOR UPDATE;
                    """;

                var row = await conn.QuerySingleOrDefaultAsync<Q01ConsecutivoRow>(sql, new { idPlantilla }, trans);
                if (row == null)
                {
                    return (0, 0);
                }

                return (row.ConsecutivoRad, row.ConsecutivoCodBarra);
            }
            catch (Exception ex)
            {
                throw new InvalidOperationException($"ExecuteQ01LockConsecutivoAsync fallo: {ex.Message}", ex);
            }
        }
        /// <summary>
        /// Actualiza los consecutivos de radicado y código de barra en la tabla system_plantilla_radicado 
        /// para la plantilla específica. Este método se ejecut
        /// </summary>
        /// <param name="conn"></param>
        /// <param name="trans"></param>
        /// <param name="idPlantilla"></param>
        /// <param name="consecutivoRad"></param>
        /// <param name="consecutivoCodBarra"></param>
        /// <returns></returns>
        /// <exception cref="InvalidOperationException"></exception>
        private static async Task ExecuteQ02UpdateConsecutivoAsync(
            IDbConnection conn,
            IDbTransaction trans,
            int idPlantilla,
            int consecutivoRad,
            int consecutivoCodBarra)
        {
            try
            {
                const string sql = """
                    /* Q02 */
                    UPDATE system_plantilla_consecutivo_radicado
                    SET Consecutivo_Rad = @consecutivoRad,
                        Consecutivo_CodBarra = @consecutivoCodBarra;
                    """;

                await conn.ExecuteAsync(sql, new { idPlantilla, consecutivoRad, consecutivoCodBarra }, trans);
            }
            catch (Exception ex)
            {
                throw new InvalidOperationException($"ExecuteQ02UpdateConsecutivoAsync fallo: {ex.Message}", ex);
            }
        }
        /// <summary>
        /// Registra el radicado en la tabla específica de la plantilla. El método es dinámico y
        /// adapta las columnas y parámetros según la configuración de la plantilla y los campos recibidos en el request. Se espera que el builder retorne un conjunto de columnas compatibles con la tabla destino, pero se maneja el caso donde no se detecten columnas para evitar errores de SQL. Además, se captura cualquier
        /// excepción durante la ejecución para proporcionar un mensaje claro del error ocurrido.
        /// </summary>
        /// <param name="conn"></param>
        /// <param name="trans"></param>
        /// <param name="tablaPlantilla"></param>
        /// <param name="request"></param>
        /// <param name="camposDinamicosPlantilla"></param>
        /// <param name="idUsuarioRadicador"></param>
        /// <param name="consecutivoRad"></param>
        /// <param name="consecutivoCodBarra"></param>
        /// <returns></returns>
        /// <exception cref="InvalidOperationException"></exception>
        private async Task<int> ExecuteQ03InsertPlantillaAsync(
            IDbConnection conn,
            IDbTransaction trans,
            string tablaPlantilla,
            RegistrarRadicacionEntranteRequestDto request,
            IReadOnlyCollection<DetallePlantillaRadicado> camposDinamicosPlantilla,
            ParametrosRadicadosDto parametrosBackendResult,
            int idUsuarioRadicador,
            string consecutivoRadTexto,
            string consecutivoCodBarraTexto)
        {
            try
            {
                var buildResult = _registroPlantillaBuilder.Build(
                    request,
                    camposDinamicosPlantilla,
                    parametrosBackendResult,
                    idUsuarioRadicador,
                    consecutivoRadTexto,
                    consecutivoCodBarraTexto);

                if (buildResult.Columns.Count == 0)
                {
                    throw new InvalidOperationException($"No se detectaron columnas para insertar en tabla {tablaPlantilla}.");
                }

                var sql = $"""
                    /* Q03 */
                    INSERT INTO {tablaPlantilla}
                        ({string.Join(", ", buildResult.Columns)})
                    VALUES
                        ({string.Join(", ", buildResult.Columns.Select(c => "@" + GetParamName(c)))});
                    SELECT LAST_INSERT_ID();
                    """;

                var id = await conn.ExecuteScalarAsync<int?>(sql, buildResult.Parameters, trans);
                return id ?? 0;
            }
            catch (Exception ex)
            {
                throw new InvalidOperationException($"ExecuteQ03InsertPlantillaAsync fallo: {ex.Message}", ex);
            }
        }

        private static async Task ExecuteQ04InsertRelacionesAsync(
            IDbConnection conn,
            IDbTransaction trans,
            RegistrarRadicacionEntranteRequestDto request,
            int idRadicadoPlantilla,
            int consecutivoPadre)
        {
            try
            {
                var relacionesHijo = request.radicadoRelacionados
                    .Where(r => r != null
                        && (!string.IsNullOrWhiteSpace(r.consecutivoRelacionadohijo)
                            || r.idregistroradicadohijo > 0
                            || r.idplantillahijo > 0))
                    .ToList();

                if (relacionesHijo.Count == 0)
                {
                    return;
                }

                var columnasTabla = await CargarColumnasTablaAsync(conn, trans, "ra_entr_relacion_radicados");

                foreach (var relacionado in relacionesHijo)
                {
                    var columnas = new List<string>();
                    var parametros = new DynamicParameters();

                    AddFirstExistingColumn(columnasTabla, columnas, parametros, request.IdPlantilla,
                        "id_plantilla_padre", "ID_PLANTILLA_RADICACION_PADRE");
                    AddFirstExistingColumn(columnasTabla, columnas, parametros, idRadicadoPlantilla,
                        "id_radicado_plantilla", "ID_RADICADO_PLANTILLA_PADRE");
                    AddFirstExistingColumn(columnasTabla, columnas, parametros, consecutivoPadre,
                        "consecutivo_padre", "ID_RADICADO_GENERAL_PADRE");
                    AddFirstExistingColumn(columnasTabla, columnas, parametros, relacionado.consecutivoRelacionadohijo,
                        "consecutivo_relacionado", "ID_RADICADO_GENERAL_HIJO");
                    AddFirstExistingColumn(columnasTabla, columnas, parametros, relacionado.idregistroradicadohijo > 0 ? relacionado.idregistroradicadohijo : null,
                        "ID_RADICADO_PLANTILLA_HIJO");
                    AddFirstExistingColumn(columnasTabla, columnas, parametros, relacionado.idplantillahijo > 0 ? relacionado.idplantillahijo : null,
                        "ID_PLANTILLA_RADICACION_HIJO");

                    if (columnas.Count == 0)
                    {
                        continue;
                    }

                    var sql = $"""
                        /* Q04 */
                        INSERT INTO ra_entr_relacion_radicados
                            ({string.Join(", ", columnas)})
                        VALUES
                            ({string.Join(", ", columnas.Select(c => "@" + GetParamName(c)))});
                        """;

                    await conn.ExecuteAsync(sql, parametros, trans);
                }
            }
            catch (Exception ex)
            {
                throw new InvalidOperationException($"ExecuteQ04InsertRelacionesAsync fallo: {ex.Message}", ex);
            }
        }
        /// <summary>
        /// Inserts a new record into the 'ra_registro_general_radicacion' table using the specified parameters and
        /// database connection within the given transaction.
        /// </summary>
        /// <param name="conn">The database connection to use for executing the insert operation. Must be open and valid.</param>
        /// <param name="trans">The database transaction within which the insert operation will be executed. Must be associated with the
        /// provided connection.</param>
        /// <param name="idPlantilla">The identifier of the template to associate with the new record.</param>
        /// <param name="idRadicadoPlantilla">The identifier of the template registration to associate with the new record.</param>
        /// <param name="nombrePlantilla">The name of the template to store in the new record. Cannot be null.</param>
        /// <param name="consecutivoRadTexto">The text value representing the consecutive registration number to store in the new record. Cannot be null.</param>
        /// <param name="consecutivoCodBarraTexto">The text value representing the barcode consecutive number to store in the new record. Cannot be null.</param>
        /// <returns>A task that represents the asynchronous insert operation.</returns>
        /// <exception cref="InvalidOperationException">Thrown if no compatible columns are detected for insertion or if an error occurs during the insert
        /// operation.</exception>
        private async Task ExecuteQ05InsertRegistroGeneralAsync(
            IDbConnection conn,
            IDbTransaction trans,
            int idPlantilla,
            int idRadicadoPlantilla,
            string nombrePlantilla,
            string consecutivoRadTexto,
            string consecutivoCodBarraTexto)
        {
            try
            {
                var columnasTabla = await CargarColumnasTablaAsync(conn, trans, "ra_registro_general_radicacion");
                var columnas = new List<string>();
                var parametros = new DynamicParameters();
                var buildResult = _registroGeneralBuilder.Build(
                    idPlantilla,
                    idRadicadoPlantilla,
                    nombrePlantilla,
                    consecutivoRadTexto,
                    consecutivoCodBarraTexto);

                foreach (var campo in buildResult.Campos)
                {
                    AddFirstExistingColumn(
                        columnasTabla,
                        columnas,
                        parametros,
                        campo.Valor,
                        campo.Candidatos.ToArray());
                }

                if (columnas.Count == 0)
                {
                    throw new InvalidOperationException("No se detectaron columnas compatibles para Q05 (ra_registro_general_radicacion).");
                }

                var sql = $"""
                    /* Q05 */
                    INSERT INTO ra_registro_general_radicacion
                        ({string.Join(", ", columnas)})
                    VALUES
                        ({string.Join(", ", columnas.Select(c => "@" + GetParamName(c)))});
                    """;

                await conn.ExecuteAsync(sql, parametros, trans);
            }
            catch (Exception ex)
            {
                throw new InvalidOperationException($"ExecuteQ05InsertRegistroGeneralAsync fallo: {ex.Message}", ex);
            }
        }

        private async Task<int> ExecuteQ06InsertSolicitudRespuestaAsync(
            IDbConnection conn,
            IDbTransaction trans,
            RegistrarRadicacionEntranteRequestDto request,
            ParametrosRadicadosDto parametrosBackendResult,
            int idUsuarioRadicador,
            int idUsuarioGestion,
            int idRadicadoPlantilla,
            string radicadoTexto)
        {
            try
            {
                var columnasTabla = await CargarColumnasTablaAsync(conn, trans, "ra_respuesta_radicado");
                var columnas = new List<string>();
                var parametros = new DynamicParameters();
                var buildResult = _registroSolicitudRespuestaBuilder.Build(
                    request,
                    parametrosBackendResult,
                    idUsuarioRadicador,
                    idUsuarioGestion,
                    idRadicadoPlantilla,
                    radicadoTexto);

                foreach (var campo in buildResult.Campos)
                {
                    AddFirstExistingColumn(
                        columnasTabla,
                        columnas,
                        parametros,
                        campo.Valor,
                        campo.Candidatos.ToArray());
                }

                if (columnas.Count == 0)
                {
                    throw new InvalidOperationException("No se detectaron columnas compatibles para Q06 (ra_respuesta_radicado).");
                }

                var sql = $"""
                    /* Q06 */
                    INSERT INTO ra_respuesta_radicado
                        ({string.Join(", ", columnas)})
                    VALUES
                        ({string.Join(", ", columnas.Select(c => "@" + GetParamName(c)))});
                    SELECT LAST_INSERT_ID();
                    """;

                var id = await conn.ExecuteScalarAsync<int?>(sql, parametros, trans);
                return id ?? 0;
            }
            catch (Exception ex)
            {
                throw new InvalidOperationException($"ExecuteQ06InsertSolicitudRespuestaAsync fallo: {ex.Message}", ex);
            }
        }

        private async Task ExecuteQ07InsertLogRespuestaAsync(
            IDbConnection conn,
            IDbTransaction trans,
            int idRespuesta,
            int idUsuarioRadicador,
            int idUsuarioGestion,
            string ipUsuario,
            string moduloRegistro,
            string userOper)
        {
            try
            {
                var columnasTabla = await CargarColumnasTablaAsync(conn, trans, "ra_log_respuesta_radicado");
                var columnas = new List<string>();
                var parametros = new DynamicParameters();
                var buildResult = _registroLogRespuestalBuilder.Build(
                    idRespuesta,
                    idUsuarioRadicador,
                    idUsuarioGestion,
                    ipUsuario,
                    moduloRegistro,
                    userOper);

                foreach (var campo in buildResult.Campos)
                {
                    AddFirstExistingColumn(
                        columnasTabla,
                        columnas,
                        parametros,
                        campo.Valor,
                        campo.Candidatos.ToArray());
                }

                if (columnas.Count == 0)
                {
                    return;
                }

                var sql = $"""
                    /* Q07 */
                    INSERT INTO ra_log_respuesta_radicado
                        ({string.Join(", ", columnas)})
                    VALUES
                        ({string.Join(", ", columnas.Select(c => "@" + GetParamName(c)))});
                    """;

                await conn.ExecuteAsync(sql, parametros, trans);
            }
            catch (Exception ex)
            {
                throw new InvalidOperationException($"ExecuteQ07InsertLogRespuestaAsync fallo: {ex.Message}", ex);
            }
        }
        /// <summary>
        /// Inserts the initial state record for a radicado into the 'ra_rad_estados_modulo_radicacion' table
        /// asynchronously using the provided request and parameters.
        /// </summary>
        /// <param name="conn">The database connection to use for executing the insert operation. Must be open and valid for the duration
        /// of the method call.</param>
        /// <param name="trans">The database transaction within which the insert operation will be executed. The transaction must be active
        /// and associated with the provided connection.</param>
        /// <param name="request">The request data containing information required to build the initial state record for the radicado. Cannot
        /// be null.</param>
        /// <param name="parametrosBackendResult">The backend parameters used to supplement the data for the initial state record. Cannot be null.</param>
        /// <param name="idUsuarioRadicador">The identifier of the user performing the radicado registration.</param>
        /// <param name="idRadicadoPlantilla">The identifier of the radicado template to associate with the initial state record.</param>
        /// <param name="consecutivo">The consecutive number assigned to the radicado for this operation.</param>
        /// <param name="consecutivoRadicadoTexto">The textual representation of the radicado's consecutive number. Cannot be null.</param>
        /// <returns>
        /// The identifier generated in <c>ra_rad_estados_modulo_radicacion</c> for the inserted initial state.
        /// Returns <c>0</c> when Q08 is skipped because no compatible columns were resolved.
        /// </returns>
        /// <exception cref="InvalidOperationException">Thrown if an error occurs while building or executing the insert statement.</exception>
        private async Task<int> ExecuteQ08InsertEstadoInicialAsync(
            IDbConnection conn,
            IDbTransaction trans,
            RegistrarRadicacionEntranteRequestDto request,
            ParametrosRadicadosDto parametrosBackendResult,
            SystemPlantillaRadicado plantilla,
            int idUsuarioRadicador,
            int idRadicadoPlantilla,
            int consecutivo,
            string consecutivoRadicadoTexto)
        {
            try
            {
                var columnasTabla = await CargarColumnasTablaAsync(conn, trans, "ra_rad_estados_modulo_radicacion");
                var columnas = new List<string>();
                var parametros = new DynamicParameters();
                var buildResult = _registroEstadoIniciallBuilder.Build(
                    request,
                    parametrosBackendResult,
                    plantilla,
                    idUsuarioRadicador,
                    idRadicadoPlantilla,
                    consecutivo,
                    consecutivoRadicadoTexto);

                foreach (var campo in buildResult.Campos)
                {
                    AddFirstExistingColumn(
                        columnasTabla,
                        columnas,
                        parametros,
                        campo.Valor,
                        campo.Candidatos.ToArray());
                }

                if (columnas.Count == 0)
                {
                    return 0;
                }

                var sql = $"""
                    /* Q08 */
                    INSERT INTO ra_rad_estados_modulo_radicacion
                        ({string.Join(", ", columnas)})
                    VALUES
                        ({string.Join(", ", columnas.Select(c => "@" + GetParamName(c)))});
                    SELECT LAST_INSERT_ID();
                    """;

                var idEstadoRadicado = await conn.ExecuteScalarAsync<int?>(sql, parametros, trans);
                return idEstadoRadicado ?? 0;
            }
            catch (Exception ex)
            {
                throw new InvalidOperationException($"ExecuteQ08InsertEstadoInicialAsync fallo: {ex.Message}", ex);
            }
        }

        private static async Task ExecuteQ09InsertPqrAsync(
            IDbConnection conn,
            IDbTransaction trans,
            RegistrarRadicacionEntranteRequestDto request,
            int idUsuarioRadicador,
            int idRadicadoPlantilla,
            int consecutivo)
        {
            try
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
                    remitente = GetRemitenteTexto(request),
                    asunto = request.ASUNTO,
                    idUsuarioRadicador
                }, trans);
            }
            catch (Exception ex)
            {
                throw new InvalidOperationException($"ExecuteQ09InsertPqrAsync fallo: {ex.Message}", ex);
            }
        }

        private static string ResolvePlantillaTableName(string nombrePlantillaRadicado)
        {
            if (string.IsNullOrWhiteSpace(nombrePlantillaRadicado))
            {
                throw new InvalidOperationException("Nombre de plantilla radicado vacío.");
            }

            var trimmed = nombrePlantillaRadicado.Trim();
            if (!Regex.IsMatch(trimmed, "^[A-Za-z0-9_]+$"))
            {
                throw new InvalidOperationException($"Nombre de plantilla inválido: {trimmed}");
            }

            return trimmed;
        }

        private static bool IsUnknownColumnError(Exception ex, string columnName)
        {
            return ex.Message.Contains("Unknown column", StringComparison.OrdinalIgnoreCase)
                && ex.Message.Contains($"'{columnName}'", StringComparison.OrdinalIgnoreCase);
        }

        private static string GetRemitenteNombre(RegistrarRadicacionEntranteRequestDto request)
        {
            return request.Remitente?.Nombre?.Trim() ?? string.Empty;
        }

        private static string GetDestinatarioNombre(RegistrarRadicacionEntranteRequestDto request)
        {
            return request.Destinatario?.Destinatario?.Trim() ?? string.Empty;
        }

        private static string GetRemitenteTexto(RegistrarRadicacionEntranteRequestDto request)
        {
            var nombre = GetRemitenteNombre(request);
            if (string.IsNullOrWhiteSpace(nombre))
            {
                return request.Remitente?.id_Dest_Ext > 0
                    ? request.Remitente.id_Dest_Ext.ToString()
                    : string.Empty;
            }

            return nombre;
        }

        private static long GetDestinatarioExternoId(RegistrarRadicacionEntranteRequestDto request)
        {
            if ((request.Remitente?.id_Dest_Ext ?? 0) > 0)
            {
                return request.Remitente!.id_Dest_Ext;
            }

            var campoIdentificacion = request.Campos.FirstOrDefault(c =>
                string.Equals(c.NombreCampo, "Destinatario_Externo_id_Dest_Ext", StringComparison.OrdinalIgnoreCase));

            if (long.TryParse(campoIdentificacion?.Valor, out var parsed) && parsed > 0)
            {
                return parsed;
            }

            return 0;
        }

        private static long GetRemitDestInternoId(RegistrarRadicacionEntranteRequestDto request)
        {
            if ((request.Destinatario?.id_Remit_Dest_Int ?? 0) > 0)
            {
                return request.Destinatario!.id_Remit_Dest_Int;
            }

            var campoInterno = request.Campos.FirstOrDefault(c =>
                string.Equals(c.NombreCampo, "Remit_Dest_Interno_id_Remit_Dest_Int", StringComparison.OrdinalIgnoreCase) ||
                string.Equals(c.NombreCampo, "id_remit_dest_int", StringComparison.OrdinalIgnoreCase));

            if (long.TryParse(campoInterno?.Valor, out var parsed) && parsed > 0)
            {
                return parsed;
            }

            return 0;
        }

        private static DateTime ResolveFechaVence(RegistrarRadicacionEntranteRequestDto request)
        {
            if (DateTime.TryParse(request.FECHALIMITERESPUESTA, out var fecha))
            {
                return fecha.Date;
            }

            var campoFecha = request.Campos.FirstOrDefault(c =>
                string.Equals(c.NombreCampo, "FECHALIMITERESPUESTA", StringComparison.OrdinalIgnoreCase));
            if (DateTime.TryParse(campoFecha?.Valor, out fecha))
            {
                return fecha.Date;
            }

            return DateTime.UtcNow.Date;
        }

        private static int ResolveCodigoSede(RegistrarRadicacionEntranteRequestDto request, ParametrosRadicadosDto parametrosBackendResult)
        {
            var campoCodigoSede = request.Campos.FirstOrDefault(c =>
                string.Equals(c.NombreCampo, "Codigo_Sede", StringComparison.OrdinalIgnoreCase));
            if (int.TryParse(campoCodigoSede?.Valor, out var codigoSede) && codigoSede > 0)
            {
                return codigoSede;
            }

            return parametrosBackendResult.IdSedeNombre.IdSede > 0 ? parametrosBackendResult.IdSedeNombre.IdSede : 0;
        }

        private static int ResolveIdAreaRemitDestInterno(RegistrarRadicacionEntranteRequestDto request, ParametrosRadicadosDto parametrosBackendResult)
        {
            var campoIdArea = request.Campos.FirstOrDefault(c =>
                string.Equals(c.NombreCampo, "Id_area_remit_dest_interno", StringComparison.OrdinalIgnoreCase) ||
                string.Equals(c.NombreCampo, "ID_AREA", StringComparison.OrdinalIgnoreCase) ||
                string.Equals(c.NombreCampo, "id_area", StringComparison.OrdinalIgnoreCase));
            if (int.TryParse(campoIdArea?.Valor, out var idArea) && idArea > 0)
            {
                return idArea;
            }

            return parametrosBackendResult.NombreAreaRemitdest.IdArea > 0 ? parametrosBackendResult.NombreAreaRemitdest.IdArea : 0;
        }

        private static string SolicitaCuerpoRadicado(
            int idArea,
            int codigoPlantilla,
            string consecutivoRadicadoString,
            int areaPadLength = 4,
            int plantillaPadLength = 2,
            int yearDigits = 2)
        {
            if (areaPadLength <= 0)
            {
                throw new ArgumentOutOfRangeException(nameof(areaPadLength), "areaPadLength must be greater than zero.");
            }

            if (plantillaPadLength <= 0)
            {
                throw new ArgumentOutOfRangeException(nameof(plantillaPadLength), "plantillaPadLength must be greater than zero.");
            }

            if (yearDigits <= 0 || yearDigits > 4)
            {
                throw new ArgumentOutOfRangeException(nameof(yearDigits), "yearDigits must be between 1 and 4.");
            }

            var yearText = DateTime.Now.Year.ToString();
            var anioRadic = yearText.Length <= yearDigits
                ? yearText.PadLeft(yearDigits, '0')
                : yearText.Substring(yearText.Length - yearDigits, yearDigits);

            var preConsecutivo =
                anioRadic +
                idArea.ToString().PadLeft(areaPadLength, '0') +
                codigoPlantilla.ToString().PadLeft(plantillaPadLength, '0');

            var consecutivoNormalizado = (consecutivoRadicadoString ?? string.Empty).PadLeft(5, '0');
            return preConsecutivo + consecutivoNormalizado;
        }

        private static int? ResolveTipoDocEntrante(RegistrarRadicacionEntranteRequestDto request, ParametrosRadicadosDto parametrosBackendResult)
        {
            if (request.Tipo_tramite?.tipo_doc_entrante > 0)
            {
                return request.Tipo_tramite.tipo_doc_entrante;
            }

            var campoTipoDocEntrante = request.Campos.FirstOrDefault(c =>
                string.Equals(c.NombreCampo, "tipo_doc_entrante_id_tipo_doc_entrante", StringComparison.OrdinalIgnoreCase) ||
                string.Equals(c.NombreCampo, "tipo_doc_entrante", StringComparison.OrdinalIgnoreCase));
            if (int.TryParse(campoTipoDocEntrante?.Valor, out var idTipoDoc) && idTipoDoc > 0)
            {
                return idTipoDoc;
            }

            return parametrosBackendResult.TipoDocEntrante.IdTipoDocEntrante > 0
                ? parametrosBackendResult.TipoDocEntrante.IdTipoDocEntrante
                : null;
        }

        private static async Task<HashSet<string>> CargarColumnasTablaAsync(IDbConnection conn, IDbTransaction trans, string tableName)
        {
            try
            {
                const string sql = """
                    SELECT COLUMN_NAME
                    FROM information_schema.columns
                    WHERE table_schema = DATABASE()
                      AND table_name = @tableName;
                    """;

                var columnas = await conn.QueryAsync<string>(sql, new { tableName }, trans);
                return columnas.Where(c => !string.IsNullOrWhiteSpace(c))
                    .ToHashSet(StringComparer.OrdinalIgnoreCase);
            }
            catch (Exception ex)
            {
                throw new InvalidOperationException($"CargarColumnasTablaAsync fallo: {ex.Message}", ex);
            }
        }

        private static void AddFirstExistingColumn(
            HashSet<string> columnasTabla,
            List<string> columnasInsert,
            DynamicParameters parametros,
            object? valor,
            params string[] candidatos)
        {
            foreach (var candidato in candidatos)
            {
                if (!columnasTabla.Contains(candidato))
                {
                    continue;
                }

                if (columnasInsert.Any(c => string.Equals(c, candidato, StringComparison.OrdinalIgnoreCase)))
                {
                    return;
                }

                columnasInsert.Add(candidato);
                parametros.Add(GetParamName(candidato), valor);
                return;
            }
        }

        private static string GetParamName(string columnName)
        {
            return Regex.Replace(columnName, "[^A-Za-z0-9_]", "_");
        }

        private sealed class Q01ConsecutivoRow
        {
            public int ConsecutivoRad { get; set; }
            public int ConsecutivoCodBarra { get; set; }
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
