using Dapper;
using MiApp.DTOs.DTOs.Errors;
using MiApp.DTOs.DTOs.Utilidades;
using MiApp.DTOs.DTOs.Workflow.RutaTrabajo;
using MiApp.DTOs.DTOs.Radicacion.Tramite;
using MiApp.Models.Models.Workflow.RutaTrabajo;
using MiApp.Repository.Repositorio.DataAccess;
using System.Data;
using System.Text.RegularExpressions;

namespace MiApp.Repository.Repositorio.Workflow.RutaTrabajo
{
    /// <summary>
    /// Repository para registrar atomicamente una tarea workflow y su metadata asociada.
    /// </summary>
    public interface IRegistroRadicadoTareaWorkflowRepository
    {
        /// <summary>
        /// Registra una tarea workflow en INICIO_TAREAS_WORKFLOW, DAT_ADIC_TAR{NombreRuta}
        /// y ESTADOS_TAREA_WORKFLOW dentro de una sola transaccion.
        /// </summary>
        Task<AppResponses<RegistroTareaWorkflowResultDto>> RegistrarTareaWorkflowAsync(
            int idRuta,
            string nombreRuta,
            int idGabinete,
            int? idImagen,
            int idActividadWorkflow,
            int idUsuarioWorkflow,
            int idFlujoTrabajo,
            int idActiovidadFujoTrabajo,
            int idUsuarioWorkflowFlujoTrabajo,
            int estadoActividaModuloRad,
            int estadoModuloRadicado,
            int estadoRecuperacionFlujoTrabajo,
            IReadOnlyCollection<RelacionCamposRutaWorklflowDto> relaciones,
            DateTime fechaIni,
            string defaultDbAlias);

        Task<AppResponses<RegistroTareaWorkflowResultDto>> RegistrarTareaWorkflowAsync(
            int idRuta,
            string nombreRuta,
            int idGabinete,
            int? idImagen,
            int idActividadWorkflow,
            int idUsuarioWorkflow,
            int idFlujoTrabajo,
            int idActiovidadFujoTrabajo,
            int idUsuarioWorkflowFlujoTrabajo,
            int estadoActividaModuloRad,
            int estadoModuloRadicado,
            int estadoRecuperacionFlujoTrabajo,
            IReadOnlyCollection<RelacionCamposRutaWorklflowDto> relaciones,
            DateTime fechaIni,
            string defaultDbAlias, DatabaseOperationDiagnostics? diagnostic);
    }

    public interface IRegistroWorkflowSinSeleccion
    {
        /// <summary>Crea o recupera una tarea Workflow sin selección inicial y sin cambiar el contrato de los consumidores anteriores.</summary>
        /// <param name="idRuta">Ruta canónica validada por backend.</param>
        /// <param name="nombreRuta">Nombre validado de la ruta y sufijo de su tabla dinámica.</param>
        /// <param name="idGabinete">Gabinete configurado para el trámite.</param>
        /// <param name="idImagen">Imagen inicial opcional; no almacena documentos.</param>
        /// <param name="idActividadWorkflow">Actividad inicial del grupo del propietario.</param>
        /// <param name="idUsuarioWorkflow">Identidad Workflow validada del actor.</param>
        /// <param name="idFlujoTrabajo">Flujo backend o cero para una ruta.</param>
        /// <param name="idActiovidadFujoTrabajo">Identidad del nodo registrado del flujo, distinta de la actividad.</param>
        /// <param name="idUsuarioWorkflowFlujoTrabajo">Usuario específico del flujo cuando aplica.</param>
        /// <param name="estadoActividaModuloRad">Marcador de gestión en Radicación; cero para traspaso de modalidad1.</param>
        /// <param name="estadoModuloRadicado">Configuración de gestión de respuesta independiente del marcador de Radicación.</param>
        /// <param name="estadoRecuperacionFlujoTrabajo">Estado inicial de recuperación preparado por backend.</param>
        /// <param name="relaciones">Mapeo backend con consecutivo definitivo y valores documentales.</param>
        /// <param name="fechaIni">Fecha operativa capturada para la creación.</param>
        /// <param name="defaultDbAlias">Alias Workflow autenticado.</param>
        /// <param name="diagnostic">Causa y commit internos, excluidos de la respuesta pública.</param>
        /// <param name="tareaEsperada">Vínculo previo de respuesta o cero, usado para rechazar cruces.</param>
        /// <returns>Tarea creada o recuperada, o fallo conservado en el diagnóstico interno.</returns>
         Task<AppResponses<RegistroTareaWorkflowResultDto>> RegistrarTareaWorkflowSinSeleccionAsync(
            int idRuta,
            string nombreRuta,
            int idGabinete,
            int? idImagen,
            int idActividadWorkflow,
            int idUsuarioWorkflow,
            int idFlujoTrabajo,
            int idActiovidadFujoTrabajo,
            int idUsuarioWorkflowFlujoTrabajo,
            int estadoActividaModuloRad,
            int estadoModuloRadicado,
            int estadoRecuperacionFlujoTrabajo,
            IReadOnlyCollection<RelacionCamposRutaWorklflowDto> relaciones,
            DateTime fechaIni,
            string defaultDbAlias, DatabaseOperationDiagnostics? diagnostic, long tareaEsperada);
    }

    public sealed partial class RegistroRadicadoTareaWorkflowRepository : IRegistroRadicadoTareaWorkflowRepository, IRegistroWorkflowSinSeleccion
    {
        private static readonly Regex SafeRouteRegex = new("^[A-Za-z0-9_]+$", RegexOptions.Compiled);
        private readonly IDbConnectionFactory _dbConnectionFactory;

        public RegistroRadicadoTareaWorkflowRepository(IDbConnectionFactory dbConnectionFactory)
        {
            _dbConnectionFactory = dbConnectionFactory;
        }

        /// <inheritdoc />
        public async Task<AppResponses<RegistroTareaWorkflowResultDto>> RegistrarTareaWorkflowAsync(
            int idRuta,
            string nombreRuta,
            int idGabinete,
            int? idImagen,
            int idActividadWorkflow,
            int idUsuarioWorkflow,
            int idFlujoTrabajo,
            int idActiovidadFujoTrabajo,
            int idUsuarioWorkflowFlujoTrabajo,
            int estadoActividaModuloRad,
            int estadoModuloRadicado,
            int estadoRecuperacionFlujoTrabajo,
            IReadOnlyCollection<RelacionCamposRutaWorklflowDto> relaciones,
            DateTime fechaIni,
            string defaultDbAlias)
            => await RegistrarTareaWorkflowAsync(idRuta, nombreRuta, idGabinete, idImagen, idActividadWorkflow, idUsuarioWorkflow, idFlujoTrabajo, idActiovidadFujoTrabajo, idUsuarioWorkflowFlujoTrabajo, estadoActividaModuloRad, estadoModuloRadicado, estadoRecuperacionFlujoTrabajo, relaciones, fechaIni, defaultDbAlias, null);

        /// <summary>Conserva la creación anterior con selección inicial para los consumidores existentes.</summary>
        /// <param name="idRuta">Ruta canónica validada por backend.</param>
        /// <param name="nombreRuta">Nombre validado de la ruta y sufijo de su tabla dinámica.</param>
        /// <param name="idGabinete">Gabinete configurado para el trámite.</param>
        /// <param name="idImagen">Imagen inicial opcional; no almacena documentos.</param>
        /// <param name="idActividadWorkflow">Actividad inicial del grupo del propietario.</param>
        /// <param name="idUsuarioWorkflow">Identidad Workflow validada del actor.</param>
        /// <param name="idFlujoTrabajo">Flujo backend o cero para una ruta.</param>
        /// <param name="idActiovidadFujoTrabajo">Identidad del nodo registrado del flujo, distinta de la actividad.</param>
        /// <param name="idUsuarioWorkflowFlujoTrabajo">Usuario específico del flujo cuando aplica.</param>
        /// <param name="estadoActividaModuloRad">Marcador de gestión en Radicación; cero para traspaso de modalidad1.</param>
        /// <param name="estadoModuloRadicado">Configuración de gestión de respuesta independiente del marcador de Radicación.</param>
        /// <param name="estadoRecuperacionFlujoTrabajo">Estado inicial de recuperación preparado por backend.</param>
        /// <param name="relaciones">Mapeo backend con consecutivo definitivo y valores documentales.</param>
        /// <param name="fechaIni">Fecha operativa capturada para la creación.</param>
        /// <param name="defaultDbAlias">Alias Workflow autenticado.</param>
        /// <param name="diagnostic">Causa y commit internos, excluidos de la respuesta pública.</param>
        /// <returns>Tarea creada o recuperada, o fallo conservado en el diagnóstico interno.</returns>
        public async Task<AppResponses<RegistroTareaWorkflowResultDto>> RegistrarTareaWorkflowAsync(
            int idRuta,
            string nombreRuta,
            int idGabinete,
            int? idImagen,
            int idActividadWorkflow,
            int idUsuarioWorkflow,
            int idFlujoTrabajo,
            int idActiovidadFujoTrabajo,
            int idUsuarioWorkflowFlujoTrabajo,
            int estadoActividaModuloRad,
            int estadoModuloRadicado,
            int estadoRecuperacionFlujoTrabajo,
            IReadOnlyCollection<RelacionCamposRutaWorklflowDto> relaciones,
            DateTime fechaIni,
            string defaultDbAlias, DatabaseOperationDiagnostics? diagnostic)
            => await RegistrarTareaWorkflowConSeleccionAsync(idRuta, nombreRuta, idGabinete, idImagen, idActividadWorkflow, idUsuarioWorkflow, idFlujoTrabajo, idActiovidadFujoTrabajo, idUsuarioWorkflowFlujoTrabajo, estadoActividaModuloRad, estadoModuloRadicado, estadoRecuperacionFlujoTrabajo, relaciones, fechaIni, defaultDbAlias, diagnostic, true, 0);

        /// <summary>Crea o recupera de forma idempotente la tarea de modalidad1, con marcador0 y selección nula.</summary>
        /// <param name="idRuta">Ruta canónica validada por backend.</param>
        /// <param name="nombreRuta">Nombre validado de la ruta y sufijo de su tabla dinámica.</param>
        /// <param name="idGabinete">Gabinete configurado para el trámite.</param>
        /// <param name="idImagen">Imagen inicial opcional; no almacena documentos.</param>
        /// <param name="idActividadWorkflow">Actividad inicial del grupo del propietario.</param>
        /// <param name="idUsuarioWorkflow">Identidad Workflow validada del actor.</param>
        /// <param name="idFlujoTrabajo">Flujo backend o cero para una ruta.</param>
        /// <param name="idActiovidadFujoTrabajo">Identidad del nodo registrado del flujo, distinta de la actividad.</param>
        /// <param name="idUsuarioWorkflowFlujoTrabajo">Usuario específico del flujo cuando aplica.</param>
        /// <param name="estadoActividaModuloRad">Marcador de gestión en Radicación; cero para traspaso de modalidad1.</param>
        /// <param name="estadoModuloRadicado">Configuración de gestión de respuesta independiente del marcador de Radicación.</param>
        /// <param name="estadoRecuperacionFlujoTrabajo">Estado inicial de recuperación preparado por backend.</param>
        /// <param name="relaciones">Mapeo backend con consecutivo definitivo y valores documentales.</param>
        /// <param name="fechaIni">Fecha operativa capturada para la creación.</param>
        /// <param name="defaultDbAlias">Alias Workflow autenticado.</param>
        /// <param name="diagnostic">Causa y commit internos, excluidos de la respuesta pública.</param>
        /// <param name="tareaEsperada">Vínculo previo de respuesta o cero, usado para rechazar cruces.</param>
        /// <returns>Tarea creada o recuperada, o fallo conservado en el diagnóstico interno.</returns>
        public async Task<AppResponses<RegistroTareaWorkflowResultDto>> RegistrarTareaWorkflowSinSeleccionAsync(
            int idRuta,
            string nombreRuta,
            int idGabinete,
            int? idImagen,
            int idActividadWorkflow,
            int idUsuarioWorkflow,
            int idFlujoTrabajo,
            int idActiovidadFujoTrabajo,
            int idUsuarioWorkflowFlujoTrabajo,
            int estadoActividaModuloRad,
            int estadoModuloRadicado,
            int estadoRecuperacionFlujoTrabajo,
            IReadOnlyCollection<RelacionCamposRutaWorklflowDto> relaciones,
            DateTime fechaIni,
            string defaultDbAlias, DatabaseOperationDiagnostics? diagnostic, long tareaEsperada)
            => await RegistrarTareaWorkflowConSeleccionAsync(idRuta, nombreRuta, idGabinete, idImagen, idActividadWorkflow, idUsuarioWorkflow, idFlujoTrabajo, idActiovidadFujoTrabajo, idUsuarioWorkflowFlujoTrabajo, estadoActividaModuloRad, estadoModuloRadicado, estadoRecuperacionFlujoTrabajo, relaciones, fechaIni, defaultDbAlias, diagnostic, false, tareaEsperada);

        /// <summary>Comparte la transacción de creación y separa explícitamente la selección y recuperación del traspaso.</summary>
        /// <param name="idRuta">Ruta canónica validada por backend.</param>
        /// <param name="nombreRuta">Nombre validado de la ruta y sufijo de su tabla dinámica.</param>
        /// <param name="idGabinete">Gabinete configurado para el trámite.</param>
        /// <param name="idImagen">Imagen inicial opcional; no almacena documentos.</param>
        /// <param name="idActividadWorkflow">Actividad inicial del grupo del propietario.</param>
        /// <param name="idUsuarioWorkflow">Identidad Workflow validada del actor.</param>
        /// <param name="idFlujoTrabajo">Flujo backend o cero para una ruta.</param>
        /// <param name="idActiovidadFujoTrabajo">Identidad del nodo registrado del flujo, distinta de la actividad.</param>
        /// <param name="idUsuarioWorkflowFlujoTrabajo">Usuario específico del flujo cuando aplica.</param>
        /// <param name="estadoActividaModuloRad">Marcador de gestión en Radicación; cero para traspaso de modalidad1.</param>
        /// <param name="estadoModuloRadicado">Configuración de gestión de respuesta independiente del marcador de Radicación.</param>
        /// <param name="estadoRecuperacionFlujoTrabajo">Estado inicial de recuperación preparado por backend.</param>
        /// <param name="relaciones">Mapeo backend con consecutivo definitivo y valores documentales.</param>
        /// <param name="fechaIni">Fecha operativa capturada para la creación.</param>
        /// <param name="defaultDbAlias">Alias Workflow autenticado.</param>
        /// <param name="diagnostic">Causa y commit internos, excluidos de la respuesta pública.</param>
        /// <param name="seleccionarInicialmente">Conserva selección de consumidores anteriores; falso para modalidad1.</param>
        /// <param name="tareaEsperada">Vínculo previo de respuesta o cero, usado para rechazar cruces.</param>
        /// <returns>Tarea creada o recuperada, o fallo conservado en el diagnóstico interno.</returns>
        private async Task<AppResponses<RegistroTareaWorkflowResultDto>> RegistrarTareaWorkflowConSeleccionAsync(
            int idRuta,
            string nombreRuta,
            int idGabinete,
            int? idImagen,
            int idActividadWorkflow,
            int idUsuarioWorkflow,
            int idFlujoTrabajo,
            int idActiovidadFujoTrabajo,
            int idUsuarioWorkflowFlujoTrabajo,
            int estadoActividaModuloRad,
            int estadoModuloRadicado,
            int estadoRecuperacionFlujoTrabajo,
            IReadOnlyCollection<RelacionCamposRutaWorklflowDto> relaciones,
            DateTime fechaIni,
            string defaultDbAlias, DatabaseOperationDiagnostics? diagnostic, bool seleccionarInicialmente, long tareaEsperada)
        {
            if (idRuta <= 0) return Validation("idRuta", "IdRuta requerido");
            if (string.IsNullOrWhiteSpace(nombreRuta)) return Validation("nombreRuta", "NombreRuta requerido");
            if (!SafeRouteRegex.IsMatch(nombreRuta.Trim())) return Validation("nombreRuta", "NombreRuta invalido");
            if (idGabinete <= 0) return Validation("idGabinete", "IdGabinete requerido");
            if (idActividadWorkflow <= 0) return Validation("idActividadWorkflow", "IdActividadWorkflow requerido");
            if (idUsuarioWorkflow <= 0) return Validation("idUsuarioWorkflow", "IdUsuarioWorkflow requerido");
            if (idFlujoTrabajo < 0) return Validation("IdFlujoTrabajo", "IdFlujoTrabajo invalido");
            if (idActiovidadFujoTrabajo < 0) return Validation("IdActiovidadFujoTrabajo", "IdActiovidadFujoTrabajo invalido");
            if (idUsuarioWorkflowFlujoTrabajo < 0) return Validation("idUsuarioWorkflowFlujoTrabajo", "IdUsuarioWorkflowFlujoTrabajo invalido");
            if (string.IsNullOrWhiteSpace(defaultDbAlias)) return Validation("defaultDbAlias", "DefaultDbAlias requerido");
            if (relaciones == null) return Validation("relaciones", "RelacionCamposRutaWorklflowDto requerido");

            var rutaNormalizada = nombreRuta.Trim();
            var nombreTablaDinamica = $"DAT_ADIC_TAR{rutaNormalizada}";
            IDbConnection? conn = null;
            IDbTransaction? trans = null;
            var paso = "Q00";

            try
            {
                conn = await _dbConnectionFactory.GetOpenConnectionAsync(defaultDbAlias.Trim());
                trans = conn.BeginTransaction();

                paso = "Q01";
                await ValidateRouteAsync(conn, trans, idRuta, rutaNormalizada);

                if (!seleccionarInicialmente)
                {
                    if (estadoActividaModuloRad != 0) throw new InvalidOperationException("El traspaso Workflow requiere marcador cero.");
                    var existente = await BloquearRutaYRecuperarTareaDelRadicadoAsync(conn, trans, idRuta, rutaNormalizada, idGabinete, idUsuarioWorkflow, idActividadWorkflow, idFlujoTrabajo, idActiovidadFujoTrabajo, idUsuarioWorkflowFlujoTrabajo, relaciones, tareaEsperada);
                    if (existente > 0)
                    {
                        diagnostic?.AttemptCommit(); trans.Commit(); diagnostic?.ConfirmCommit();
                        return new AppResponses<RegistroTareaWorkflowResultDto> { success = true, message = "OK", data = new RegistroTareaWorkflowResultDto { idTareaWorkflow = existente }, errors = [] };
                    }
                }

                paso = "Q02";
                var inicio = new InicioTareasWorkflow
                {
                    Rutas_Workflow_id_Ruta = idRuta,
                    Fecha_Ini_Workflow = fechaIni,
                    Flag_sistema = 1,
                    id_dat_ext = 0
                };

                var lastInsertId = await InsertInicioTareaAsync(conn, trans, inicio);

                paso = "Q03";
                await InsertDatosAdicionalesAsync(
                    conn,
                    trans,
                    nombreTablaDinamica,
                    lastInsertId,
                    idGabinete,
                    idImagen,
                    idFlujoTrabajo,
                    estadoModuloRadicado,
                    relaciones);

                paso = "Q04";
                var estado = new EstadosTareaWorkflow
                {
                    Inicio_Tareas_Workflow_Rutas_Workflow_id_Ruta = idRuta,
                    Inicio_Tareas_Workflow_id_Tarea = lastInsertId,
                    Id_Actividad = idActividadWorkflow,
                    FECHA_INICIO = fechaIni,
                    FECHA_SELECCION = seleccionarInicialmente ? fechaIni : null,
                    Duracion_Inicio_Seleccion = 0,
                    ESTADO_PRIORIDAD = 0,
                    ESTADO_TAREA = 0,
                    Id_Usuario = idUsuarioWorkflow,
                    ID_FLUJO_TRABAJO = idFlujoTrabajo,
                    ID_ACTIVIDAD_FLUJO_TRABAJO = idActiovidadFujoTrabajo,
                    ID_USUARIO_WORKFLOW_FLUJO_TRABAJO = idUsuarioWorkflowFlujoTrabajo,
                    ESTADO_RECUPERACION_FLUJO_TRABAJO = estadoRecuperacionFlujoTrabajo,
                    ESTADO_ACTIVIDA_MODULO_RAD = estadoActividaModuloRad
                };

                await InsertEstadoAsync(conn, trans, estado);

                paso = "commit";
                diagnostic?.AttemptCommit();
                trans.Commit();
                diagnostic?.ConfirmCommit();

                return new AppResponses<RegistroTareaWorkflowResultDto>
                {
                    success = true,
                    message = "OK",
                    data = new RegistroTareaWorkflowResultDto
                    {
                        idTareaWorkflow = lastInsertId
                    },
                    errors = []
                };
            }
            catch (Exception ex)
            {
                diagnostic?.Capture("register-wf-task:" + paso, ex);
                try { trans?.Rollback(); }
                catch (Exception rollbackError)
                {
                    diagnostic?.CaptureSecondary("rollback-wf-task", rollbackError);
                }

                return new AppResponses<RegistroTareaWorkflowResultDto>
                {
                    success = false,
                    message = $"RegistrarTareaWorkflowAsync fallo en {paso}",
                    data = null,
                    errors =
                    [
                        new AppError
                        {
                            Type = "Exception",
                            Field = paso,
                            Message = ex.Message
                        }
                    ]
                };
            }
            finally
            {
                if (diagnostic == null)
                {
                    trans?.Dispose();
                    conn?.Dispose();
                }
                else
                {
                    try { trans?.Dispose(); }
                    catch (Exception cleanupError) { diagnostic.CaptureSecondary("dispose-wf-transaction", cleanupError); }
                    try { conn?.Dispose(); }
                    catch (Exception cleanupError) { diagnostic.CaptureSecondary("dispose-wf-connection", cleanupError); }
                }
            }
        }

        private static async Task ValidateRouteAsync(IDbConnection conn, IDbTransaction trans, int idRuta, string nombreRuta)
        {
            const string sql = """
                /*Q01*/
                SELECT COUNT(1)
                FROM rutas_workflow
                WHERE id_Ruta = @idRuta
                  AND Nombre_Ruta = @nombreRuta;
                """;

            var exists = await conn.ExecuteScalarAsync<int>(sql, new { idRuta, nombreRuta }, trans);
            if (exists <= 0)
            {
                throw new InvalidOperationException("NombreRuta no valida contra rutas_workflow.");
            }
        }

        private static async Task<long> InsertInicioTareaAsync(IDbConnection conn, IDbTransaction trans, InicioTareasWorkflow inicio)
        {
            const string sql = """
                /*Q02*/
                INSERT INTO INICIO_TAREAS_WORKFLOW
                (
                    Rutas_Workflow_id_Ruta,
                    Fecha_Ini_Workflow,
                    Flag_sistema,
                    id_dat_ext
                )
                VALUES
                (
                    @Rutas_Workflow_id_Ruta,
                    @Fecha_Ini_Workflow,
                    @Flag_sistema,
                    @id_dat_ext
                );
                SELECT LAST_INSERT_ID();
                """;

            return await conn.ExecuteScalarAsync<long>(sql, inicio, trans);
        }

        private static async Task InsertDatosAdicionalesAsync(
            IDbConnection conn,
            IDbTransaction trans,
            string tableName,
            long lastInsertId,
            int idGabinete,
            int? idImagen,
            int idFlujoTrabajo,
            int estadoModuloRadicado,
            IReadOnlyCollection<RelacionCamposRutaWorklflowDto> relaciones)
        {
            var columnasTabla = await CargarColumnasTablaAsync(conn, trans, tableName);
            var columnas = new List<string>();
            var parametros = new DynamicParameters();

            AddColumn(columnasTabla, columnas, parametros, "INICIO_TAREAS_WORKFLOW_ID_TAREA", lastInsertId);
            AddColumn(columnasTabla, columnas, parametros, "ID_GABINETE", idGabinete);
            AddColumn(columnasTabla, columnas, parametros, "ID_IMAGEN", idImagen);
            AddColumn(columnasTabla, columnas, parametros, "FLUJO_TRABAJO_WF", idFlujoTrabajo);
            AddColumn(columnasTabla, columnas, parametros, "estado_modulo_radicado", estadoModuloRadicado);

            foreach (var relacion in relaciones)
            {
                if (string.IsNullOrWhiteSpace(relacion.NombreCampoRuta))
                {
                    continue;
                }

                var nombreColumna = relacion.NombreCampoRuta.Trim();
                if (!SafeRouteRegex.IsMatch(nombreColumna))
                {
                    throw new InvalidOperationException($"NombreCampoRuta invalido: {nombreColumna}");
                }

                if (!columnasTabla.TryGetValue(nombreColumna, out var tipoColumna))
                {
                    throw new InvalidOperationException($"Campo dinamico no existe en {tableName}: {nombreColumna}");
                }

                if (columnas.Any(c => string.Equals(c, nombreColumna, StringComparison.OrdinalIgnoreCase)))
                {
                    continue;
                }

                columnas.Add(nombreColumna);
                parametros.Add(GetParameterName(nombreColumna), NormalizeDynamicValue(tipoColumna, relacion.DatoCampoPlantilla));
            }

            if (columnas.Count == 0)
            {
                throw new InvalidOperationException($"No hay columnas validas para insertar en {tableName}");
            }

            var sql = $"""
                /*Q03*/
                INSERT INTO {tableName}
                ({string.Join(", ", columnas)})
                VALUES ({string.Join(", ", columnas.Select(GetParameterName))});
                """;

            await conn.ExecuteAsync(sql, parametros, trans);
        }

        private static async Task InsertEstadoAsync(IDbConnection conn, IDbTransaction trans, EstadosTareaWorkflow estado)
        {
            const string sql = """
                /*Q04*/
                INSERT INTO ESTADOS_TAREA_WORKFLOW
                (
                    Inicio_Tareas_Workflow_Rutas_Workflow_id_Ruta,
                    Inicio_Tareas_Workflow_id_Tarea,
                    Id_Actividad,
                    FECHA_INICIO,
                    FECHA_SELECCION,
                    Duracion_Inicio_Seleccion,
                    ESTADO_PRIORIDAD,
                    ESTADO_TAREA,
                    Id_Usuario,
                    ID_FLUJO_TRABAJO,
                    ID_ACTIVIDAD_FLUJO_TRABAJO,
                    ID_USUARIO_WORKFLOW_FLUJO_TRABAJO,
                    ESTADO_RECUPERACION_FLUJO_TRABAJO,
                    ESTADO_ACTIVIDA_MODULO_RAD
                )
                VALUES
                (
                    @Inicio_Tareas_Workflow_Rutas_Workflow_id_Ruta,
                    @Inicio_Tareas_Workflow_id_Tarea,
                    @Id_Actividad,
                    @FECHA_INICIO,
                    @FECHA_SELECCION,
                    @Duracion_Inicio_Seleccion,
                    @ESTADO_PRIORIDAD,
                    @ESTADO_TAREA,
                    @Id_Usuario,
                    @ID_FLUJO_TRABAJO,
                    @ID_ACTIVIDAD_FLUJO_TRABAJO,
                    @ID_USUARIO_WORKFLOW_FLUJO_TRABAJO,
                    @ESTADO_RECUPERACION_FLUJO_TRABAJO,
                    @ESTADO_ACTIVIDA_MODULO_RAD
                );
                """;

            await conn.ExecuteAsync(sql, estado, trans);
        }

        private static async Task<Dictionary<string, string>> CargarColumnasTablaAsync(IDbConnection conn, IDbTransaction trans, string tableName)
        {
            const string sql = """
                SELECT COLUMN_NAME, DATA_TYPE
                FROM information_schema.columns
                WHERE table_schema = DATABASE()
                  AND table_name = @tableName;
                """;

            var columnas = await conn.QueryAsync<ColumnMetadata>(sql, new { tableName }, trans);
            return columnas
                .Where(c => !string.IsNullOrWhiteSpace(c.COLUMN_NAME))
                .ToDictionary(c => c.COLUMN_NAME, c => c.DATA_TYPE, StringComparer.OrdinalIgnoreCase);
        }

        private static void AddColumn(
            Dictionary<string, string> columnasTabla,
            List<string> columnas,
            DynamicParameters parametros,
            string columnName,
            object? value)
        {
            if (!columnasTabla.ContainsKey(columnName))
            {
                throw new InvalidOperationException($"CAMPO NO DEFINIDO EN PROMPT / no existe en tabla: {columnName}");
            }

            columnas.Add(columnName);
            parametros.Add(GetParameterName(columnName), value);
        }

        private static object? NormalizeDynamicValue(string dataType, object? value)
        {
            if (value is string text
                && string.IsNullOrWhiteSpace(text)
                && IsDateType(dataType))
            {
                return string.Equals(dataType, "date", StringComparison.OrdinalIgnoreCase)
                    ? DateTime.Today
                    : DateTime.Now;
            }

            return value;
        }

        private static bool IsDateType(string dataType)
        {
            return string.Equals(dataType, "date", StringComparison.OrdinalIgnoreCase)
                || string.Equals(dataType, "datetime", StringComparison.OrdinalIgnoreCase)
                || string.Equals(dataType, "timestamp", StringComparison.OrdinalIgnoreCase);
        }

        private static string GetParameterName(string columnName) => "@" + Regex.Replace(columnName, "[^A-Za-z0-9_]", "_");

        private sealed class ColumnMetadata
        {
            public string COLUMN_NAME { get; set; } = string.Empty;
            public string DATA_TYPE { get; set; } = string.Empty;
        }

        private static AppResponses<RegistroTareaWorkflowResultDto> Validation(string field, string message)
        {
            return new AppResponses<RegistroTareaWorkflowResultDto>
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
