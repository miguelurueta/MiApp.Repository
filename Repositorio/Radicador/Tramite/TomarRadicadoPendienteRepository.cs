using MiApp.Repository.Repositorio.DataAccess;
using MiApp.DTOs.DTOs.Errors;
using MiApp.DTOs.DTOs.Utilidades;
using MiApp.Repository.DataAccess;
using Dapper;

namespace MiApp.Repository.Repositorio.Radicador.Tramite
{
    public interface ITomarRadicadoPendienteRepository
    {
        Task<AppResponses<TomarRadicadoPendienteRegistroRow>> SolicitaRegistro(
            long idEstadoRadicado,
            string defaultDbAlias);

        Task<AppResponses<TomarRadicadoPendienteActivoRow?>> SolicitaActivoExistente(
            int idPlantilla,
            int idUsuarioRadicador,
            long idEstadoRadicado,
            string defaultDbAlias);

        /// <summary>Activa un pendiente propio bajo la exclusión compartida con el alta, conservando el vínculo en módulo sin tarea.</summary>
        /// <param name="idEstadoRadicado">Estado exacto que debe encontrarse pendiente.</param>
        /// <param name="idPlantilla">Plantilla backend del radicado y del control de activo.</param>
        /// <param name="idUsuarioRadicador">Radicador relacionado con el actor autenticado.</param>
        /// <param name="idTareaWorkflow">Tarea confirmada o nulo para conservar el campo en la modalidad sin Workflow.</param>
        /// <param name="defaultDbAlias">Alias DA del contexto autenticado.</param>
        /// <returns>Cantidad de filas activadas o rechazo controlado por estado/activo del mismo contexto.</returns>
        Task<AppResponses<int>> TomaPendiente(
            long idEstadoRadicado,
            int idPlantilla,
            int idUsuarioRadicador,
            long? idTareaWorkflow,
            string defaultDbAlias);
    }

    public sealed class TomarRadicadoPendienteRepository : ITomarRadicadoPendienteRepository
    {
        private readonly IDapperCrudEngine _dapperCrudEngine;
        private readonly IDbConnectionFactory? _dbConnectionFactory;

        /// <summary>Conserva la construcción histórica de consumidores que solo consultan; la activación requiere la fábrica DA.</summary>
        /// <param name="dapperCrudEngine">Motor de las consultas existentes del módulo.</param>
        public TomarRadicadoPendienteRepository(IDapperCrudEngine dapperCrudEngine) : this(dapperCrudEngine,null) { }

        /// <summary>Compone las lecturas existentes y la fábrica de la transacción DA que coordina la toma con el alta.</summary>
        /// <param name="dapperCrudEngine">Motor de consultas de registros y activos del módulo.</param>
        /// <param name="dbConnectionFactory">Fábrica DA requerida para activar estados bajo la exclusión compartida.</param>
        public TomarRadicadoPendienteRepository(IDapperCrudEngine dapperCrudEngine, IDbConnectionFactory? dbConnectionFactory)
        {
            _dapperCrudEngine = dapperCrudEngine;
            _dbConnectionFactory = dbConnectionFactory;
        }

        /// <summary>Consulta el estado solicitado y conserva su propietario, plantilla, clave de trámite, clasificación y dirección por separado.</summary>
        /// <param name="idEstadoRadicado">Identificador exacto del estado que el servicio validará antes de la toma.</param>
        /// <param name="defaultDbAlias">Alias autenticado de Radicación.</param>
        /// <returns>Estado encontrado o fallo controlado compatible con el contrato existente.</returns>
        public async Task<AppResponses<TomarRadicadoPendienteRegistroRow>> SolicitaRegistro(
            long idEstadoRadicado,
            string defaultDbAlias)
        {
            if (idEstadoRadicado <= 0)
            {
                return Failure<TomarRadicadoPendienteRegistroRow>(
                    "RADICACION_TOMAR_PENDIENTE_VALIDATION",
                    "IdEstadoRadicado requerido",
                    "El identificador del radicado es obligatorio.",
                    "idEstadoRadicado");
            }

            if (string.IsNullOrWhiteSpace(defaultDbAlias))
            {
                return Failure<TomarRadicadoPendienteRegistroRow>(
                    "RADICACION_TOMAR_PENDIENTE_VALIDATION",
                    "DefaultDbAlias requerido",
                    "No fue posible identificar la base de datos.",
                    "defaultDbAlias");
            }

            try
            {
                var result = await _dapperCrudEngine.GetAllAsync<TomarRadicadoPendienteRegistroRow>(
                    ConstruirConsultaRegistroPendiente(idEstadoRadicado, defaultDbAlias));
                if (!result.Success)
                {
                    var diagnostic = new DatabaseOperationDiagnostics();
                    diagnostic.Capture("read-pending-record", result.Cause);
                    diagnostic.ThrowIfFailed();
                }
                if (!result.Success || result.Data == null)
                {
                    return Failure<TomarRadicadoPendienteRegistroRow>(
                        "RADICACION_TOMAR_PENDIENTE_REPOSITORY_ERROR",
                        result.Message,
                        "No fue posible consultar el radicado pendiente.",
                        "idEstadoRadicado");
                }

                var row = result.Data.FirstOrDefault();
                if (row == null)
                {
                    return Failure<TomarRadicadoPendienteRegistroRow>(
                        "RADICACION_TOMAR_PENDIENTE_NOT_FOUND",
                        "Registro no encontrado",
                        "No se encontro el radicado pendiente solicitado.",
                        "idEstadoRadicado");
                }

                return Success(row);
            }
            catch (DatabaseOperationDiagnosticException) { throw; }
            catch (Exception ex)
            {
                var diagnostic = new DatabaseOperationDiagnostics();
                diagnostic.Capture("read-pending-record", ex);
                throw new DatabaseOperationDiagnosticException(diagnostic);
            }

        }

        public async Task<AppResponses<TomarRadicadoPendienteActivoRow?>> SolicitaActivoExistente(
            int idPlantilla,
            int idUsuarioRadicador,
            long idEstadoRadicado,
            string defaultDbAlias)
        {
            if (idPlantilla <= 0 || idUsuarioRadicador <= 0)
            {
                return Failure<TomarRadicadoPendienteActivoRow?>(
                    "RADICACION_TOMAR_PENDIENTE_VALIDATION",
                    "Parametros requeridos",
                    "No fue posible validar si ya existe un radicado activo.",
                    "idUsuarioRadicador");
            }

            try
            {
                var result = await _dapperCrudEngine.GetAllAsync<TomarRadicadoPendienteActivoRow>(
                    BuildActivoOptions(idPlantilla, idUsuarioRadicador, idEstadoRadicado, defaultDbAlias));
                if (!result.Success)
                {
                    var diagnostic = new DatabaseOperationDiagnostics();
                    diagnostic.Capture("read-existing-active", result.Cause);
                    diagnostic.ThrowIfFailed();
                }
                if (!result.Success || result.Data == null)
                {
                    return Failure<TomarRadicadoPendienteActivoRow?>(
                        "RADICACION_TOMAR_PENDIENTE_REPOSITORY_ERROR",
                        result.Message,
                        "No fue posible validar si ya existe un radicado activo.",
                        "idUsuarioRadicador");
                }

                return new AppResponses<TomarRadicadoPendienteActivoRow?>
                {
                    success = true,
                    message = "OK",
                    data = result.Data.FirstOrDefault(),
                    errors = []
                };
            }
            catch (DatabaseOperationDiagnosticException) { throw; }
            catch (Exception ex)
            {
                var diagnostic = new DatabaseOperationDiagnostics();
                diagnostic.Capture("read-existing-active", ex);
                throw new DatabaseOperationDiagnosticException(diagnostic);
            }

        }

        /// <summary>Activa un pendiente propio bajo la exclusión compartida con el alta, conservando el vínculo en módulo sin tarea.</summary>
        /// <param name="idEstadoRadicado">Estado exacto que debe encontrarse pendiente.</param>
        /// <param name="idPlantilla">Plantilla backend del radicado y del control de activo.</param>
        /// <param name="idUsuarioRadicador">Radicador relacionado con el actor autenticado.</param>
        /// <param name="idTareaWorkflow">Tarea confirmada o nulo para conservar el campo en la modalidad sin Workflow.</param>
        /// <param name="defaultDbAlias">Alias DA del contexto autenticado.</param>
        /// <returns>Cantidad de filas activadas o rechazo controlado por estado/activo del mismo contexto.</returns>
        public async Task<AppResponses<int>> TomaPendiente(
            long idEstadoRadicado,
            int idPlantilla,
            int idUsuarioRadicador,
            long? idTareaWorkflow,
            string defaultDbAlias)
        {
            if (idEstadoRadicado <= 0 || idPlantilla <= 0 || idUsuarioRadicador <= 0 || idTareaWorkflow <= 0)
            {
                return Failure<int>(
                    "RADICACION_TOMAR_PENDIENTE_VALIDATION",
                    "Parametros requeridos",
                    "No fue posible validar el radicado para tomar pendiente.",
                    "idEstadoRadicado");
            }

            System.Data.IDbConnection? conexion = null;
            System.Data.IDbTransaction? transaccion = null;
            var diagnostico = new DatabaseOperationDiagnostics();
            try
            {
                if (_dbConnectionFactory == null)
                    throw new InvalidOperationException("Se requiere fabrica DA para coordinar la activacion del pendiente.");
                conexion = await _dbConnectionFactory.GetOpenConnectionAsync(defaultDbAlias);
                transaccion = conexion.BeginTransaction(System.Data.IsolationLevel.ReadCommitted);
                if (await ExclusionActivoRadicacion.BloquearPlantillaYConsultarActivoAsync(
                    conexion, transaccion, idPlantilla, idUsuarioRadicador, idEstadoRadicado))
                {
                    transaccion.Rollback();
                    return Failure<int>(
                        "RADICACION_TOMAR_PENDIENTE_ACTIVE_EXISTS",
                        "Existe otro radicado activo para el radicador y la plantilla.",
                        "Finaliza o envia a pendiente el radicado activo antes de continuar.", "estado");
                }
                var escrituraTarea = idTareaWorkflow.HasValue ? ", id_tarea_workflow = @idTareaWorkflow" : string.Empty;
                var filas = await conexion.ExecuteAsync($"""
                    UPDATE ra_rad_estados_modulo_radicacion SET estado = 0{escrituraTarea}
                    WHERE id_estado_radicado = @idEstadoRadicado AND estado = 1
                      AND id_usuario_radicado = @idUsuarioRadicador
                      AND system_plantilla_radicado_id_Plantilla = @idPlantilla
                    """, new { idEstadoRadicado, idPlantilla, idUsuarioRadicador, idTareaWorkflow }, transaccion);
                if (filas > 1) throw new InvalidOperationException("La toma no afecto un unico estado DA.");
                diagnostico.AttemptCommit();
                transaccion.Commit();
                diagnostico.ConfirmCommit();

                return new AppResponses<int>
                {
                    success = true,
                    message = filas == 1 ? "OK" : "Sin filas actualizadas",
                    data = filas,
                    errors = []
                };
            }
            catch (Exception ex)
            {
                diagnostico.Capture("update-pending-state", ex);
                try { transaccion?.Rollback(); }
                catch (Exception secundaria) { diagnostico.CaptureSecondary("rollback-pending-state", secundaria); }
                throw new DatabaseOperationDiagnosticException(diagnostico);
            }
            finally
            {
                try { transaccion?.Dispose(); }
                catch (Exception secundaria) { diagnostico.CaptureSecondary("dispose-transaction-pending-state", secundaria); }
                try { conexion?.Dispose(); }
                catch (Exception secundaria) { diagnostico.CaptureSecondary("dispose-connection-pending-state", secundaria); }
                diagnostico.ThrowIfFailed();
            }

        }

        /// <summary>Construye la lectura parametrizada del estado solicitado con clave concreta, clasificación interna y dirección separadas.</summary>
        /// <param name="idEstadoRadicado">Identificador exacto del estado; el servicio verifica propietario y plantilla antes de tomarlo.</param>
        /// <param name="defaultDbAlias">Alias DA autenticado de la consulta.</param>
        /// <returns>Consulta de un registro con las proyecciones necesarias para validar y responder la toma.</returns>
        private static QueryOptions ConstruirConsultaRegistroPendiente(long idEstadoRadicado, string defaultDbAlias)
        {
            return new QueryOptions
            {
                TableName = "ra_rad_estados_modulo_radicacion",
                RawSelect = string.Join(", ", new[]
                {
                    "ra_rad_estados_modulo_radicacion.id_estado_radicado AS IdEstadoRadicado",
                    "ra_rad_estados_modulo_radicacion.id_radicado AS IdRadicado",
                    "ra_rad_estados_modulo_radicacion.consecutivo_radicado AS ConsecutivoRadicado",
                    "COALESCE(ra_rad_estados_modulo_radicacion.id_tarea_workflow, 0) AS IdTareaWorkflow",
                    "ra_rad_estados_modulo_radicacion.estado AS Estado",
                    "ra_rad_estados_modulo_radicacion.id_usuario_radicado AS IdUsuarioRadicador",
                    "ra_rad_estados_modulo_radicacion.system_plantilla_radicado_id_Plantilla AS IdPlantilla",
                    "ra_rad_estados_modulo_radicacion.tipo_plantilla_radicado AS TipoPlantillaRadicado",
                    "ra_rad_estados_modulo_radicacion.tipo_doc_entrante_id_Tipo_Doc_Entrante AS IdTipoDocEntrante",
                    "COALESCE(ra_rad_estados_modulo_radicacion.remitente, '') AS Remitente",
                    "COALESCE(tde.Descripcion_Doc, '') AS Tramite",
                    "COALESCE(tde.id_gabinete, 0) AS IdGabinete",
                    "COALESCE(tde.nombre_gabinete_workflow, '') AS NombreGabinete",
                    "COALESCE(tde.tipo_tramite, 0) AS IdTipoTramite",
                    "COALESCE(tde.util_tipo_modulo_envio, 0) AS UtilTipoModuloEnvio",
                    "COALESCE(tde.nombre_tramite, tde.Descripcion_Doc, '') AS NombreTramite",
                    "COALESCE(tde.ID_WF_FLUJOS_TRABAJO, 0) AS IdFlujoTrabajo",
                    "COALESCE(tde.id_ruta, 0) AS IdRutaWorkflow",
                    "COALESCE(tde.ID_RA_WF_GRUPOS_WORKFLOW_TRAMITE, 0) AS IdGrupoWorkflowTramite",
                    "COALESCE(tde.codigo_gabinete_workflow, 0) AS CodigoGabineteWorkflow",
                    "COALESCE(tde.activo_modulo_respuesta, 0) AS ActivoModuloRespuesta",
                    "COALESCE(spr.util_estado_pendiente_rad, 0) AS UtilEstadoPendienteRad"
                }),
                Joins =
                [
                    "LEFT JOIN tipo_doc_entrante AS tde ON tde.id_Tipo_Doc_Entrante = ra_rad_estados_modulo_radicacion.tipo_doc_entrante_id_Tipo_Doc_Entrante",
                    "LEFT JOIN system_plantilla_radicado AS spr ON spr.id_Plantilla = ra_rad_estados_modulo_radicacion.system_plantilla_radicado_id_Plantilla"
                ],
                Filters = new Dictionary<string, object>
                {
                    { "id_estado_radicado", idEstadoRadicado }
                },
                Limit = 1,
                DefaultAlias = defaultDbAlias
            };
        }

        private static QueryOptions BuildActivoOptions(
            int idPlantilla,
            int idUsuarioRadicador,
            long idEstadoRadicado,
            string defaultDbAlias)
        {
            return new QueryOptions
            {
                TableName = "ra_rad_estados_modulo_radicacion",
                RawSelect = "id_estado_radicado AS IdEstadoRadicado, consecutivo_radicado AS ConsecutivoRadicado",
                RawConditions =
                [
                    "WHERE estado = @estado",
                    "AND id_usuario_radicado = @idUsuarioRadicador",
                    "AND system_plantilla_radicado_id_Plantilla = @idPlantilla",
                    "AND id_estado_radicado <> @idEstadoRadicado"
                ],
                RawParameters = new Dictionary<string, object>
                {
                    { "estado", 0 },
                    { "idUsuarioRadicador", idUsuarioRadicador },
                    { "idPlantilla", idPlantilla },
                    { "idEstadoRadicado", idEstadoRadicado }
                },
                Limit = 1,
                DefaultAlias = defaultDbAlias
            };
        }

        private static QueryOptions BuildUpdateOptions(
            long idEstadoRadicado,
            int idPlantilla,
            int idUsuarioRadicador,
            long? idTareaWorkflow,
            string defaultDbAlias)
        {
            var options = new QueryOptions
            {
                TableName = "ra_rad_estados_modulo_radicacion",
                Filters = new Dictionary<string, object>
                {
                    { "id_estado_radicado", idEstadoRadicado },
                    { "estado", 1 },
                    { "id_usuario_radicado", idUsuarioRadicador },
                    { "system_plantilla_radicado_id_Plantilla", idPlantilla }
                },
                UpdateValues = new Dictionary<string, object?>
                {
                    { "estado", 0 },
                    { "id_tarea_workflow", idTareaWorkflow }
                },
                ReglasValidacionCampo = new Dictionary<string, object>
                {
                    { "estado", 0 },
                    { "id_tarea_workflow", idTareaWorkflow }
                },
                CampoParameterRegla =
                [
                    new CampoParameterRegla
                    {
                        Nombre = "estado",
                        CampoTipo = new CampoTipo { Tipo = "int", EsUnico = false }
                    },
                    new CampoParameterRegla
                    {
                        Nombre = "id_tarea_workflow",
                        CampoTipo = new CampoTipo { Tipo = "bigint", EsUnico = false }
                    }
                ],
                UseValidateCampos = false,
                DefaultAlias = defaultDbAlias
            };
            if (!idTareaWorkflow.HasValue)
            {
                options.UpdateValues.Remove("id_tarea_workflow");
                options.ReglasValidacionCampo.Remove("id_tarea_workflow");
                options.CampoParameterRegla = options.CampoParameterRegla
                    .Where(rule => rule.Nombre != "id_tarea_workflow").ToList();
            }
            return options;
        }

        private static AppResponses<T> Success<T>(T data)
        {
            return new AppResponses<T>
            {
                success = true,
                message = "OK",
                data = data,
                errors = []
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

    public sealed class TomarRadicadoPendienteRegistroRow
    {
        public long IdEstadoRadicado { get; set; }
        public long? IdRadicado { get; set; }
        public string? ConsecutivoRadicado { get; set; }
        public long IdTareaWorkflow { get; set; }
        public int Estado { get; set; }
        public int IdUsuarioRadicador { get; set; }
        public int IdPlantilla { get; set; }
        /// <summary>Dirección efectivamente persistida en el estado; nulo o desconocido no equivale a entrante.</summary>
        public int? TipoPlantillaRadicado { get; set; }
        public int? IdTipoDocEntrante { get; set; }
        public string? Remitente { get; set; }
        public string? Tramite { get; set; }
        public long? IdGabinete { get; set; }
        public string? NombreGabinete { get; set; }
        public long? IdTipoTramite { get; set; }
        public string? NombreTramite { get; set; }
        public int IdFlujoTrabajo { get; set; }
        public int IdRutaWorkflow { get; set; }
        public int IdGrupoWorkflowTramite { get; set; }
        public int CodigoGabineteWorkflow { get; set; }
        public int ActivoModuloRespuesta { get; set; }
        public int UtilEstadoPendienteRad { get; set; }
        public int UtilTipoModuloEnvio { get; set; }
    }

    public sealed class TomarRadicadoPendienteActivoRow
    {
        public long IdEstadoRadicado { get; set; }
        public string? ConsecutivoRadicado { get; set; }
    }
}
