
using Dapper;
using MiApp.DTOs.DTOs.Errors;
using MiApp.DTOs.DTOs.General;
using MiApp.DTOs.DTOs.Utilidades;
using MiApp.Models.Models.Radicacion.PlantillaRadicado;
using MiApp.Repository.DataAccess;
using MiApp.Repository.ErrorController;
using MiApp.Repository.Repositorio.DataAccess;


namespace MiApp.Repository.Repositorio.Radicador.PlantillaRadicado
{
    public interface IRaRadEstadosModuloRadicacionR
    {
        Task<AppResponse<List<RaRadEstadosModuloRadicacion>>>
            SolicitaListaEstadosModuloRadicacion(string defaultAlias);

        Task<AppResponses<bool>> ActualizaEstadoModuloRadicacio(
            string defaultDbAlias,
            long idRegistroEstado,
            int estado,
            long idTareaWorkflow);

        Task<AppResponses<bool>> ActualizaVinculosWorkflowRadicacion(
            string defaultDbAlias,
            long idRegistroEstado,
            string radicado,
            int estado,
            int idRutaWorkflow,
            long idTareaWorkflow);

        Task<AppResponse<List<object>>>
            SolicitaListaRadicadosPendientes(
                int IplantillaRadicado,
                int IdUsuarioRadicado,
                string defaultAlias,
                TableRequest request);
    }
    /// <summary>Permite conservar la causa transaccional del vínculo sin modificar a los consumidores anteriores.</summary>
    public interface IConfirmacionVinculoRadicacionConDiagnostico
    {
        /// <summary>Confirma el estado y el marcador de plantilla en la transacción DA; vincula la respuesta existente y admite su ausencia únicamente si el trámite no la requiere.</summary>
        /// <param name="defaultDbAlias">Alias DA del contexto autenticado.</param>
        /// <param name="idRegistroEstado">Estado exacto de Radicación que se vincula.</param>
        /// <param name="radicado">Consecutivo persistido del documento.</param>
        /// <param name="estado">Estado de Radicación que conserva la operación de alta.</param>
        /// <param name="idRutaWorkflow">Ruta canónica de la tarea recién creada.</param>
        /// <param name="idTareaWorkflow">Identificador de la tarea confirmada por Workflow.</param>
        /// <param name="diagnostico">Causa y limpieza internas, excluidas del contrato público.</param>
        /// <returns>Confirmación funcional cuyo fallo conserva la causa disponible en el canal interno.</returns>
        Task<AppResponses<bool>> ConfirmarVinculoWorkflowRadicacionAsync(string defaultDbAlias,long idRegistroEstado,
            string radicado,int estado,int idRutaWorkflow,long idTareaWorkflow,DatabaseOperationDiagnostics diagnostico);
    }

    public partial class RaRadEstadosModuloRadicacionR : IRaRadEstadosModuloRadicacionR,IConfirmacionVinculoRadicacionConDiagnostico
    {
        private readonly IDapperCrudEngine _DaperCrudEngine;
        private readonly IDbConnectionFactory? _dbConnectionFactory;

        public RaRadEstadosModuloRadicacionR(
            IDapperCrudEngine daperCrudEngine,
            IDbConnectionFactory? dbConnectionFactory = null)
        {
            _DaperCrudEngine = daperCrudEngine;
            _dbConnectionFactory = dbConnectionFactory;
        }

        /// <summary>Conserva el contrato de vínculo anterior y delega en la confirmación transaccional con diagnóstico interno.</summary>
        /// <param name="defaultDbAlias">Alias DA obtenido del contexto autenticado.</param>
        /// <param name="idRegistroEstado">Estado DA cuya respuesta y plantilla se vinculan.</param>
        /// <param name="radicado">Consecutivo que debe coincidir con el documento persistido.</param>
        /// <param name="estado">Estado DA conservado por la confirmación del vínculo.</param>
        /// <param name="idRutaWorkflow">Ruta Workflow validada por la preparación backend.</param>
        /// <param name="idTareaWorkflow">Tarea creada o validada para vincular al documento.</param>
        /// <returns>Confirmación funcional del vínculo o respuesta fallida compatible, sin mensajes crudos del proveedor.</returns>
        public async Task<AppResponses<bool>> ActualizaVinculosWorkflowRadicacion(
            string defaultDbAlias,
            long idRegistroEstado,
            string radicado,
            int estado,
            int idRutaWorkflow,
            long idTareaWorkflow)
        {
            var diagnostico=new DatabaseOperationDiagnostics();
            var resultado=await ConfirmarVinculoWorkflowRadicacionAsync(defaultDbAlias,idRegistroEstado,radicado,estado,idRutaWorkflow,idTareaWorkflow,diagnostico);
            return diagnostico.Failed?CrearFalloConfirmacionVinculo():resultado;
        }

        /// <summary>Confirma el estado y el marcador de plantilla en la transacción DA; vincula la respuesta existente y admite su ausencia únicamente si el trámite no la requiere.</summary>
        /// <param name="defaultDbAlias">Alias DA del contexto autenticado.</param>
        /// <param name="idRegistroEstado">Estado exacto de Radicación que se vincula.</param>
        /// <param name="radicado">Consecutivo persistido del documento.</param>
        /// <param name="estado">Estado de Radicación que conserva la operación de alta.</param>
        /// <param name="idRutaWorkflow">Ruta canónica de la tarea recién creada.</param>
        /// <param name="idTareaWorkflow">Identificador de la tarea confirmada por Workflow.</param>
        /// <param name="diagnostico">Causa y limpieza internas, excluidas del contrato público.</param>
        /// <returns>Confirmación funcional cuyo fallo conserva la causa disponible en el canal interno.</returns>
        public async Task<AppResponses<bool>> ConfirmarVinculoWorkflowRadicacionAsync(string defaultDbAlias,long idRegistroEstado,
            string radicado,int estado,int idRutaWorkflow,long idTareaWorkflow,DatabaseOperationDiagnostics diagnostico)
        {
            if (string.IsNullOrWhiteSpace(defaultDbAlias))
                return Validation("defaultDbAlias", "DefaultDbAlias requerido");
            if (idRegistroEstado <= 0)
                return Validation("idRegistroEstado", "IdRegistroEstado requerido");
            if (string.IsNullOrWhiteSpace(radicado))
                return Validation("radicado", "Radicado requerido");
            if (idRutaWorkflow <= 0)
                return Validation("idRutaWorkflow", "IdRutaWorkflow requerido");
            if (idTareaWorkflow <= 0)
                return Validation("idTareaWorkflow", "IdTareaWorkflow requerido");
            if (_dbConnectionFactory == null)
                return Validation(nameof(IDbConnectionFactory), "Fabrica de conexion requerida");

            System.Data.IDbConnection? connection=null;
            System.Data.IDbTransaction? transaction=null;
            try
            {
                connection=await _dbConnectionFactory.GetOpenConnectionAsync(defaultDbAlias.Trim());
                transaction=connection.BeginTransaction();
                var stateRows = (await connection.QueryAsync<WorkflowBindingStateRow>(
                    """
                    SELECT id_tarea_workflow AS WorkflowTaskId,
                           consecutivo_radicado AS Radicado
                    FROM ra_rad_estados_modulo_radicacion
                    WHERE id_estado_radicado = @IdRegistroEstado
                    LIMIT 2
                    FOR UPDATE;
                    """,
                    new { IdRegistroEstado = idRegistroEstado }, transaction)).AsList();
                if (stateRows.Count != 1
                    || !string.Equals(stateRows[0].Radicado, radicado.Trim(), StringComparison.Ordinal)
                    || (stateRows[0].WorkflowTaskId is > 0 && stateRows[0].WorkflowTaskId != idTareaWorkflow))
                    throw new InvalidOperationException("El estado de Radicacion no admite el vinculo Workflow solicitado.");

                var responseRows = (await connection.QueryAsync<WorkflowBindingResponseRow>(
                    """
                    SELECT ID_RESPUESTA_RADICADO AS ResponseId,
                           ID_TAREA_WF AS WorkflowTaskId,
                           ID_RUTA_WF AS WorkflowRouteId
                    FROM ra_respuesta_radicado
                    WHERE RADICADO = @Radicado
                    LIMIT 2
                    FOR UPDATE;
                    """,
                    new { Radicado = radicado.Trim() }, transaction)).AsList();
                if (responseRows.Count > 1
                    || (responseRows.Count == 0 && !await PermiteVinculoSinRespuestaAsync(connection, transaction, idRegistroEstado))
                    || (responseRows.Count == 1 && (
                        (responseRows[0].WorkflowTaskId is > 0 && responseRows[0].WorkflowTaskId != idTareaWorkflow)
                        || (responseRows[0].WorkflowRouteId is > 0 && responseRows[0].WorkflowRouteId != idRutaWorkflow))))
                    throw new InvalidOperationException("La respuesta de Radicacion no admite el vinculo Workflow solicitado.");

                if (stateRows[0].WorkflowTaskId != idTareaWorkflow)
                {
                    var stateAffected = await connection.ExecuteAsync(
                        """
                        UPDATE ra_rad_estados_modulo_radicacion
                        SET estado = @Estado, id_tarea_workflow = @IdTareaWorkflow
                        WHERE id_estado_radicado = @IdRegistroEstado
                          AND (id_tarea_workflow IS NULL OR id_tarea_workflow = 0);
                        """,
                        new { Estado = estado, IdTareaWorkflow = idTareaWorkflow, IdRegistroEstado = idRegistroEstado },
                        transaction);
                    if (stateAffected != 1)
                        throw new InvalidOperationException("No se actualizo exactamente un estado de Radicacion.");
                }

                if (responseRows.Count == 1 && (responseRows[0].WorkflowTaskId != idTareaWorkflow
                    || responseRows[0].WorkflowRouteId != idRutaWorkflow))
                {
                    var responseAffected = await connection.ExecuteAsync(
                        """
                        UPDATE ra_respuesta_radicado
                        SET ID_RUTA_WF = @IdRutaWorkflow, ID_TAREA_WF = @IdTareaWorkflow
                        WHERE ID_RESPUESTA_RADICADO = @ResponseId
                          AND (ID_TAREA_WF IS NULL OR ID_TAREA_WF = 0 OR ID_TAREA_WF = @IdTareaWorkflow)
                          AND (ID_RUTA_WF IS NULL OR ID_RUTA_WF = 0 OR ID_RUTA_WF = @IdRutaWorkflow);
                        """,
                        new
                        {
                            IdRutaWorkflow = idRutaWorkflow,
                            IdTareaWorkflow = idTareaWorkflow,
                            responseRows[0].ResponseId
                        },
                        transaction);
                    if (responseAffected != 1)
                        throw new InvalidOperationException("No se actualizo exactamente una respuesta de Radicacion.");
                }

                if (stateRows[0].WorkflowTaskId != idTareaWorkflow)
                    await ConfirmarMarcadorPlantillaVinculadaAsync(connection, transaction, idRegistroEstado, radicado);
                diagnostico.AttemptCommit();
                transaction.Commit();
                diagnostico.ConfirmCommit();
                return new AppResponses<bool> { success = true, message = "YES", data = true, errors = [] };
            }
            catch (Exception ex)
            {
                diagnostico.Capture("bind-radicacion-workflow",ex);
                try { transaction?.Rollback(); }
                catch(Exception secundaria){diagnostico.CaptureSecondary("rollback-bind-radicacion",secundaria);}
                return CrearFalloConfirmacionVinculo();
            }
            finally
            {
                try {transaction?.Dispose();}catch(Exception secundaria){diagnostico.CaptureSecondary("dispose-bind-transaction",secundaria);}
                try {connection?.Dispose();}catch(Exception secundaria){diagnostico.CaptureSecondary("dispose-bind-connection",secundaria);}
            }
        }

        /// <summary>Mantiene la respuesta de fallo del vínculo sin publicar mensajes del proveedor.</summary>
        /// <returns>Respuesta funcional fallida compatible con los consumidores anteriores.</returns>
        private static AppResponses<bool> CrearFalloConfirmacionVinculo()=>new()
        {
            success=false,message="Error al vincular Radicacion con Workflow",data=false,
            errors=[new AppError{Code="RADICACION_VINCULO_WORKFLOW_FALLIDO",UserMessage="No fue posible confirmar el vinculo con Workflow.",
                Field=nameof(ActualizaVinculosWorkflowRadicacion),Message="Error al vincular Radicacion con Workflow",Type="Technical"}]
        };

        public async Task<AppResponse<List<RaRadEstadosModuloRadicacion>>>
            SolicitaListaEstadosModuloRadicacion(string defaultAlias)
        {
            try
            {
                var opciones = new QueryOptions
                {
                    TableName = "ra_rad_estados_modulo_radicacion",
                    DefaultAlias = defaultAlias,
                    Columns = new List<string>
                    {
                        "id_estado_radicado",
                        "system_plantilla_radicado_id_Plantilla",
                        "id_radicado",
                        "consecutivo_radicado",
                        "fecha_registro",
                        "estado",
                        "remitente",
                        "id_usuario_radicado",
                        "id_tarea_workflow",
                        "tipo_doc_entrante_id_Tipo_Doc_Entrante",
                        "tipo_plantilla_radicado",
                        "log_error_wf_asing"
                    }
                };

                var resultadoD =
                    await _DaperCrudEngine.GetAllAsync<RaRadEstadosModuloRadicacion>(opciones);

                var lista = resultadoD.Data?.ToList() ?? new List<RaRadEstadosModuloRadicacion>();

                return new AppResponse<List<RaRadEstadosModuloRadicacion>>
                {
                    Success = true,
                    Message = "YES",
                    Data = lista,
                    Meta = AppMetaBuilder.Build(
                        resultadoD, 0, 0,
                        "EstadosModulo.SolicitaListaEstados", "")
                };
            }
            catch (Exception ex)
            {
                return new AppResponse<List<RaRadEstadosModuloRadicacion>>
                {
                    Success = false,
                    Message = "Error al obtener los estados del módulo radicación",
                    ErrorMessage = ex.Message,
                    Data = new List<RaRadEstadosModuloRadicacion>(),
                    Meta = null
                };
            }
        }

        public async Task<AppResponses<bool>> ActualizaEstadoModuloRadicacio(
            string defaultDbAlias,
            long idRegistroEstado,
            int estado,
            long idTareaWorkflow)
        {
            try
            {
                if (string.IsNullOrWhiteSpace(defaultDbAlias))
                {
                    return Validation("defaultDbAlias", "DefaultDbAlias requerido");
                }

                if (idRegistroEstado <= 0)
                {
                    return Validation("idRegistroEstado", "IdRegistroEstado requerido");
                }

                if (idTareaWorkflow <= 0)
                {
                    return Validation("idTareaWorkflow", "IdTareaWorkflow requerido");
                }

                var opciones = new QueryOptions
                {
                    TableName = "ra_rad_estados_modulo_radicacion",
                    DefaultAlias = defaultDbAlias.Trim(),
                    Filters = new Dictionary<string, object>
                    {
                        { "id_estado_radicado", idRegistroEstado }
                    },
                    ReglasValidacionCampo = new Dictionary<string, object>
                    {
                        { "estado", estado },
                        { "id_tarea_workflow", idTareaWorkflow }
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
                        },
                        new CampoParameterRegla
                        {
                            Nombre = "id_tarea_workflow",
                            CampoTipo = new CampoTipo
                            {
                                Tipo = "bigint",
                                EsUnico = false
                            }
                        }
                    ]
                };

                var resultado = await _DaperCrudEngine
                    .UpdateDynamicWithValidationAsync(opciones, nameof(ActualizaEstadoModuloRadicacio));

                var actualizado = resultado.Data.FirstOrDefault();
                var mensaje = resultado.Success
                    ? (actualizado ? "YES" : "Sin resultados")
                    : (string.IsNullOrWhiteSpace(resultado.ErrorMessage) ? "Error al actualizar estado del modulo de radicacion" : resultado.ErrorMessage);

                return new AppResponses<bool>
                {
                    success = resultado.Success,
                    message = mensaje,
                    data = actualizado,
                    errors = resultado.ValidationErrors?.Cast<object>().ToArray() ?? []
                };
            }
            catch (Exception ex)
            {
                return new AppResponses<bool>
                {
                    success = false,
                    message = "Error al actualizar estado del modulo de radicacion",
                    data = false,
                    errors =
                    [
                        new AppError
                        {
                            Field = nameof(ActualizaEstadoModuloRadicacio),
                            Message = ex.Message,
                            Type = "Exception"
                        }
                    ]
                };
            }
        }

        public async Task<AppResponse<List<object>>>
            SolicitaListaRadicadosPendientes(
                int IplantillaRadicado,
                int IdUsuarioRadicado,
                string defaultAlias,
                TableRequest request)
        {
            try
            {
                // ============================
                // 1. Paginación segura
                // ============================
                int page = request.PageNumber <= 0 ? 1 : request.PageNumber;
                int pageSize = request.PageSize <= 0 ? 10 : request.PageSize;
                int offset = (page - 1) * pageSize;

                // ==============================================
                // 2. QUERY PRINCIPAL (paginada)
                // ==============================================
                var opciones = new QueryOptions
                {
                    TableName = "ra_rad_estados_modulo_radicacion AS rre",
                    DefaultAlias = defaultAlias,
                    Columns = new List<string>
                    {
                        "rre.id_estado_radicado",
                        "rre.consecutivo_radicado",
                        "rre.remitente",
                        "tde.Descripcion_Doc",
                        "rre.fecha_registro"
                    },
                    Filters = new Dictionary<string, object>
                    {
                        { "rre.id_usuario_radicado", IdUsuarioRadicado },
                        { "rre.system_plantilla_radicado_id_Plantilla", IplantillaRadicado },
                        { "rre.estado", 1 }
                    },
                    Joins = new List<string>
                    {
                        "LEFT JOIN tipo_doc_entrante AS tde " +
                        "ON tde.id_Tipo_Doc_Entrante = rre.tipo_doc_entrante_id_Tipo_Doc_Entrante"
                    },
                    OrderByFields = new List<OrderByField>
                    {
                        new OrderByField
                        {
                            Column = "rre.id_estado_radicado",
                            Direction = "DESC"
                        }
                    },
                    Limit = 20000,
                    Offset = offset
                };

                var resultadoD =
                    await _DaperCrudEngine.GetAllAsync<object>(opciones);

                var lista = resultadoD.Data?.ToList() ?? new List<object>();

                // ==============================================
                // 4. RETORNO DAPER con MetaTable
                // ==============================================
                return new AppResponse<List<object>>
                {
                    Success = true,
                    Message = "YES",
                    Data = lista
                };
            }
            catch (Exception ex)
            {
                return new AppResponse<List<object>>
                {
                    Success = false,
                    Message = "Error al obtener los radicados",
                    ErrorMessage = ex.Message,
                    Data = new List<object>(),
                    Meta = null
                };
            }
        }

        private static AppResponses<bool> Validation(string field, string message)
        {
            return new AppResponses<bool>
            {
                success = false,
                message = message,
                data = false,
                errors =
                [
                    new AppError
                    {
                        Field = field,
                        Message = message,
                        Type = "Validation"
                    }
                ]
            };
        }

        /// <summary>Confirma el marcador de la plantilla de módulo 2 dentro de la misma transacción DA del vínculo.</summary>
        /// <param name="conexion">Conexión DA que mantiene bloqueados estado y respuesta.</param>
        /// <param name="transaccion">Transacción que confirma vínculo y marcador juntos.</param>
        /// <param name="idEstado">Estado exacto de Radicación que se acaba de vincular.</param>
        /// <param name="radicado">Consecutivo validado contra el estado bloqueado.</param>
        /// <returns>Tarea completada cuando el marcador es coherente o la modalidad no requiere este ajuste.</returns>
        /// <exception cref="InvalidOperationException">El contexto o marcador no admite confirmar la asignación.</exception>
        private static async Task ConfirmarMarcadorPlantillaVinculadaAsync(
            System.Data.IDbConnection conexion, System.Data.IDbTransaction transaccion, long idEstado, string radicado)
        {
            var contexto = await conexion.QuerySingleOrDefaultAsync<ContextoMarcadorPlantilla>("""
                SELECT p.Nombre_Plantilla_Radicado AS Tabla, s.id_radicado AS IdRegistro,
                       t.util_tipo_modulo_envio AS Modulo
                FROM ra_rad_estados_modulo_radicacion s
                JOIN system_plantilla_radicado p ON p.id_Plantilla = s.system_plantilla_radicado_id_Plantilla
                JOIN tipo_doc_entrante t ON t.id_Tipo_Doc_Entrante = s.tipo_doc_entrante_id_Tipo_Doc_Entrante
                  AND t.system_plantilla_radicado_id_plantilla = p.id_Plantilla
                WHERE s.id_estado_radicado = @idEstado
                """, new { idEstado }, transaccion);
            if (contexto == null) throw new InvalidOperationException("No existe contexto de plantilla para confirmar el vinculo.");
            if (contexto.Modulo != 2) return;
            if (!System.Text.RegularExpressions.Regex.IsMatch(contexto.Tabla, "^[A-Za-z_][A-Za-z0-9_]*$"))
                throw new InvalidOperationException("La tabla de plantilla no es un identificador permitido.");
            var actual = await conexion.QuerySingleOrDefaultAsync<int?>(
                $"SELECT Flag_Flow FROM `{contexto.Tabla}` WHERE id_Radicado = @IdRegistro AND Consecutivo_Rad = @radicado FOR UPDATE",
                new { contexto.IdRegistro, radicado }, transaccion);
            if (actual == 7) return;
            if (actual != 2) throw new InvalidOperationException("El marcador de plantilla no admite confirmar el vinculo.");
            var filas = await conexion.ExecuteAsync(
                $"UPDATE `{contexto.Tabla}` SET Flag_Flow = 7 WHERE id_Radicado = @IdRegistro AND Consecutivo_Rad = @radicado AND Flag_Flow = 2",
                new { contexto.IdRegistro, radicado }, transaccion);
            if (filas != 1) throw new InvalidOperationException("La confirmacion no actualizo exactamente una plantilla.");
        }

        /// <summary>Consulta la obligatoriedad backend del trámite para autorizar un vínculo sin respuesta, sin ampliar los bloqueos de la transacción existente.</summary>
        /// <param name="conexion">Conexión DA que mantiene bloqueado el estado exacto del vínculo.</param>
        /// <param name="transaccion">Transacción DA compartida por la validación y las escrituras del vínculo.</param>
        /// <param name="idEstado">Estado cuya relación de trámite y plantilla identifica la configuración autoritativa.</param>
        /// <returns>Verdadero únicamente si existe una configuración relacionada que declara requiere_respuesta igual a cero; ausencia, nulo u otros valores no autorizan.</returns>
        private static async Task<bool> PermiteVinculoSinRespuestaAsync(
            System.Data.IDbConnection conexion, System.Data.IDbTransaction transaccion, long idEstado)
        {
            var requiereRespuesta = await conexion.QuerySingleOrDefaultAsync<int?>("""
                SELECT t.requiere_respuesta
                FROM ra_rad_estados_modulo_radicacion s
                JOIN tipo_doc_entrante t ON t.id_Tipo_Doc_Entrante = s.tipo_doc_entrante_id_Tipo_Doc_Entrante
                  AND t.system_plantilla_radicado_id_plantilla = s.system_plantilla_radicado_id_Plantilla
                WHERE s.id_estado_radicado = @idEstado
                """, new { idEstado }, transaccion);
            return requiereRespuesta == 0;
        }

        private sealed class ContextoMarcadorPlantilla
        {
            public string Tabla { get; set; } = string.Empty;
            public long IdRegistro { get; set; }
            public int Modulo { get; set; }
        }

        private sealed class WorkflowBindingStateRow
        {
            public long? WorkflowTaskId { get; set; }
            public string Radicado { get; set; } = string.Empty;
        }

        private sealed class WorkflowBindingResponseRow
        {
            public long ResponseId { get; set; }
            public long? WorkflowTaskId { get; set; }
            public int? WorkflowRouteId { get; set; }
        }

    }
}

