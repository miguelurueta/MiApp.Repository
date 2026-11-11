using Dapper;
using MiApp.DTOs.DTOs.Errors;
using MiApp.DTOs.DTOs.Radicacion.Tramite;
using MiApp.DTOs.DTOs.Utilidades;
using MiApp.Models.Models.GestorDocumental.Common.Audit;
using MiApp.Models.Models.Radicacion.PlantillaRadicado;
using MiApp.Models.Models.Radicacion.TipoTramite;
using MiApp.Repository.Repositorio.DataAccess;
using System.Data;
using MiApp.Repository.Repositorio.Radicador.PlantillaRadicado;
using System.Text.RegularExpressions;

namespace MiApp.Repository.Repositorio.Radicador.Tramite
{
    public interface IRegistrarRadicacionEntranteRepository
    {
        /// <summary>Registra el documento conservando AppResponses y el contrato de consumidores anteriores ante fallos.</summary>
        /// <param name="request">Solicitud canonica del documento que se registra.</param>
        /// <param name="idUsuarioRadicador">Radicador relacionado con el actor autenticado.</param>
        /// <param name="idUsuarioGestion">Actor Gestion autenticado de la operacion.</param>
        /// <param name="defaultDbAlias">Alias DA resuelto desde el contexto autenticado.</param>
        /// <param name="ipUsuario">Origen de la operacion para auditoria.</param>
        /// <param name="tipoModuloRadicacion">Modalidad de respaldo cuando no hay configuracion backend.</param>
        /// <param name="moduloRegistro">Modulo tecnico de auditoria de Radicacion.</param>
        /// <param name="estructuraPlantilla">Configuracion persistida de la plantilla backend.</param>
        /// <param name="camposDinamicosPlantilla">Campos autorizados de la plantilla documental.</param>
        /// <param name="parametrosBackendResult">Identidades, configuracion e instante operativo resueltos en servidor.</param>
        /// <param name="citaEstructuraTipoDoEntrante">Configuracion canonica del tramite seleccionado.</param>
        /// <returns>Identificador o resultado funcional del registro, conforme al contrato de esta etapa.</returns>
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

    /// <summary>Extiende el alta existente con diagnóstico interno sin cambiar el contrato de consumidores anteriores.</summary>
    public interface IRegistrarRadicacionEntranteConDiagnostico : IRegistrarRadicacionEntranteRepository
    {
        /// <summary>Registra el alta conservando la respuesta funcional y la causa interna en un contexto independiente.</summary>
        /// <param name="request">Solicitud canónica del documento que se registra.</param>
        /// <param name="idUsuarioRadicador">Radicador relacionado con el actor autenticado.</param>
        /// <param name="idUsuarioGestion">Actor Gestión autenticado que origina el alta.</param>
        /// <param name="defaultDbAlias">Alias DA del contexto de autenticación.</param>
        /// <param name="ipUsuario">Origen de la operación para auditoría de dominio.</param>
        /// <param name="tipoModuloRadicacion">Modalidad recibida, usada como respaldo cuando falta la configuración backend.</param>
        /// <param name="moduloRegistro">Módulo técnico de auditoría de Radicación.</param>
        /// <param name="estructuraPlantilla">Configuración y tabla de la plantilla backend.</param>
        /// <param name="camposDinamicosPlantilla">Campos permitidos para la escritura documental.</param>
        /// <param name="parametrosBackendResult">Identidades, configuración e instante operativo resueltos en servidor.</param>
        /// <param name="citaEstructuraTipoDoEntrante">Configuración canónica del trámite.</param>
        /// <param name="diagnosticoPersistencia">Canal interno de causa principal y limpieza; nunca se serializa al cliente.</param>
        /// <returns>Resultado funcional del alta; el contexto conserva la causa disponible incluso cuando se devuelve fallo.</returns>
        Task<AppResponses<RegistrarRadicacionEntranteResponseDto>> RegistrarRadicacionEntranteConDiagnosticoAsync(
            RegistrarRadicacionEntranteRequestDto request, int idUsuarioRadicador, int idUsuarioGestion,
            string defaultDbAlias, string ipUsuario, int tipoModuloRadicacion, string moduloRegistro,
            SystemPlantillaRadicado estructuraPlantilla, IReadOnlyCollection<DetallePlantillaRadicado> camposDinamicosPlantilla,
            ParametrosRadicadosDto parametrosBackendResult, TipoDocEntrante citaEstructuraTipoDoEntrante,
            DatabaseOperationDiagnostics diagnosticoPersistencia);
    }

    public sealed partial class RegistrarRadicacionEntranteRepository : IRegistrarRadicacionEntranteConDiagnostico
    {
        private readonly IDbConnectionFactory _dbConnectionFactory;
        private readonly ISystemPlantillaRadicadoR _selectorPlantilla;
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

        /// <summary>Conserva la construcción existente y delega al selector compartido para revalidar la plantilla del alta.</summary>
        /// <param name="dbConnectionFactory">Fábrica existente de conexiones por contexto autenticado.</param>
        /// <param name="registroPlantillaBuilder">Construcción de campos del documento.</param>
        /// <param name="registroGeneralBuilder">Construcción del registro general.</param>
        /// <param name="registroSolicitudRespuestaBuilder">Construcción de la solicitud de respuesta.</param>
        /// <param name="registroLogRespuestalBuilder">Construcción de la auditoría de respuesta.</param>
        /// <param name="registroEstadoIniciallBuilder">Construcción del estado inicial.</param>
        /// <param name="registroRadicacionPolicyService">Política vigente de escrituras aplicables al alta.</param>
        public RegistrarRadicacionEntranteRepository(
            IDbConnectionFactory dbConnectionFactory,
            IRegistroPlantillaBuilder registroPlantillaBuilder,
            IRegistroGeneralBuilder registroGeneralBuilder,
            IRegistroSolicitudRespuestaBuilder registroSolicitudRespuestaBuilder,
            IRegistroLogRespuestalBuilder registroLogRespuestalBuilder,
            IRegistroEstadoIniciallBuilder registroEstadoIniciallBuilder,
            IRegistroRadicacionPolicyService registroRadicacionPolicyService)
            : this(dbConnectionFactory, registroPlantillaBuilder, registroGeneralBuilder, registroSolicitudRespuestaBuilder,
                registroLogRespuestalBuilder, registroEstadoIniciallBuilder, registroRadicacionPolicyService, null)
        {
        }

        /// <summary>Compone las escrituras del alta y el selector que revalida su plantilla en la misma transacción.</summary>
        /// <param name="dbConnectionFactory">Fábrica existente de conexiones por contexto autenticado.</param>
        /// <param name="registroPlantillaBuilder">Construcción de campos del documento.</param>
        /// <param name="registroGeneralBuilder">Construcción del registro general.</param>
        /// <param name="registroSolicitudRespuestaBuilder">Construcción de la solicitud de respuesta.</param>
        /// <param name="registroLogRespuestalBuilder">Construcción de la auditoría de respuesta.</param>
        /// <param name="registroEstadoIniciallBuilder">Construcción del estado inicial.</param>
        /// <param name="registroRadicacionPolicyService">Política vigente de escrituras aplicables al alta.</param>
        /// <param name="selectorPlantilla">Selector compartido; si falta en una construcción manual, usa el mismo motor/fábrica existentes.</param>
        public RegistrarRadicacionEntranteRepository(
            IDbConnectionFactory dbConnectionFactory,
            IRegistroPlantillaBuilder registroPlantillaBuilder,
            IRegistroGeneralBuilder registroGeneralBuilder,
            IRegistroSolicitudRespuestaBuilder registroSolicitudRespuestaBuilder,
            IRegistroLogRespuestalBuilder registroLogRespuestalBuilder,
            IRegistroEstadoIniciallBuilder registroEstadoIniciallBuilder,
            IRegistroRadicacionPolicyService registroRadicacionPolicyService,
            ISystemPlantillaRadicadoR? selectorPlantilla)
        {
            _dbConnectionFactory = dbConnectionFactory;
            _selectorPlantilla = selectorPlantilla ?? new SystemPlantillaRadicadoR(new MiApp.Repository.DataAccess.DapperCrudEngine(dbConnectionFactory));
            _registroPlantillaBuilder = registroPlantillaBuilder;
            _registroGeneralBuilder = registroGeneralBuilder;
            _registroSolicitudRespuestaBuilder = registroSolicitudRespuestaBuilder;
            _registroLogRespuestalBuilder = registroLogRespuestalBuilder;
            _registroEstadoIniciallBuilder = registroEstadoIniciallBuilder;
            _registroRadicacionPolicyService = registroRadicacionPolicyService;
        }

        /// <summary>Registra el documento conservando AppResponses y el contrato de consumidores anteriores ante fallos.</summary>
        /// <param name="request">Solicitud canonica del documento que se registra.</param>
        /// <param name="idUsuarioRadicador">Radicador relacionado con el actor autenticado.</param>
        /// <param name="idUsuarioGestion">Actor Gestion autenticado de la operacion.</param>
        /// <param name="defaultDbAlias">Alias DA resuelto desde el contexto autenticado.</param>
        /// <param name="ipUsuario">Origen de la operacion para auditoria.</param>
        /// <param name="tipoModuloRadicacion">Modalidad de respaldo cuando no hay configuracion backend.</param>
        /// <param name="moduloRegistro">Modulo tecnico de auditoria de Radicacion.</param>
        /// <param name="estructuraPlantilla">Configuracion persistida de la plantilla backend.</param>
        /// <param name="camposDinamicosPlantilla">Campos autorizados de la plantilla documental.</param>
        /// <param name="parametrosBackendResult">Identidades, configuracion e instante operativo resueltos en servidor.</param>
        /// <param name="citaEstructuraTipoDoEntrante">Configuracion canonica del tramite seleccionado.</param>
        /// <returns>Identificador o resultado funcional del registro, conforme al contrato de esta etapa.</returns>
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
            var diagnostico = new DatabaseOperationDiagnostics();
            var resultado = await RegistrarRadicacionEntranteConDiagnosticoAsync(request, idUsuarioRadicador,
                idUsuarioGestion, defaultDbAlias, ipUsuario, tipoModuloRadicacion, moduloRegistro, estructuraPlantilla,
                camposDinamicosPlantilla, parametrosBackendResult, citaEstructuraTipoDoEntrante, diagnostico);
            return diagnostico.Failed && resultado.meta?.Metadata?.GetValueOrDefault("Operation") as string != "revalidate-da-template"
                ? CrearRespuestaFalloPersistencia(diagnostico.Operation) : resultado;
        }

        /// <summary>Registra el alta conservando la respuesta funcional y la causa interna en un contexto independiente.</summary>
        /// <param name="request">Solicitud canónica del documento que se registra.</param>
        /// <param name="idUsuarioRadicador">Radicador relacionado con el actor autenticado.</param>
        /// <param name="idUsuarioGestion">Actor Gestión autenticado que origina el alta.</param>
        /// <param name="defaultDbAlias">Alias DA del contexto de autenticación.</param>
        /// <param name="ipUsuario">Origen de la operación para auditoría de dominio.</param>
        /// <param name="tipoModuloRadicacion">Modalidad recibida, usada como respaldo cuando falta la configuración backend.</param>
        /// <param name="moduloRegistro">Módulo técnico de auditoría de Radicación.</param>
        /// <param name="estructuraPlantilla">Configuración y tabla de la plantilla backend.</param>
        /// <param name="camposDinamicosPlantilla">Campos permitidos para la escritura documental.</param>
        /// <param name="parametrosBackendResult">Identidades, configuración e instante operativo resueltos en servidor.</param>
        /// <param name="citaEstructuraTipoDoEntrante">Configuración canónica del trámite.</param>
        /// <param name="diagnosticoPersistencia">Canal interno de causa principal y limpieza; nunca se serializa al cliente.</param>
        /// <returns>Resultado funcional del alta; el contexto conserva la causa disponible incluso cuando se devuelve fallo.</returns>
        public async Task<AppResponses<RegistrarRadicacionEntranteResponseDto>> RegistrarRadicacionEntranteConDiagnosticoAsync(
            RegistrarRadicacionEntranteRequestDto request, int idUsuarioRadicador, int idUsuarioGestion,
            string defaultDbAlias, string ipUsuario, int tipoModuloRadicacion, string moduloRegistro,
            SystemPlantillaRadicado estructuraPlantilla, IReadOnlyCollection<DetallePlantillaRadicado> camposDinamicosPlantilla,
            ParametrosRadicadosDto parametrosBackendResult, TipoDocEntrante citaEstructuraTipoDoEntrante,
            DatabaseOperationDiagnostics diagnosticoPersistencia)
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
                request.tipoModuloRadicacion = tipoModuloRadicacion;
                parametrosBackendResult.TipoDocEntrante.ExtraParametros.TryAdd("FechaOperativaRadicacion", DateTime.Now);
                parametrosBackendResult.TipoDocEntrante.ExtraParametros["TipoModuloEnvioCanonico"] =
                    citaEstructuraTipoDoEntrante.util_tipo_modulo_envio > 0 ? citaEstructuraTipoDoEntrante.util_tipo_modulo_envio : tipoModuloRadicacion;
                parametrosBackendResult.TipoDocEntrante.ExtraParametros["TipoModuloEnvioBackend"] = citaEstructuraTipoDoEntrante.util_tipo_modulo_envio;
                parametrosBackendResult.TipoDocEntrante.FlowTipo = citaEstructuraTipoDoEntrante.flow_tipo;
                parametrosBackendResult.TipoDocEntrante.RequiereRespuesta = citaEstructuraTipoDoEntrante.requiere_respuesta;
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

                var decision = _registroRadicacionPolicyService.Evaluate(request, citaEstructuraTipoDoEntrante);
                conn = await _dbConnectionFactory.GetOpenConnectionAsync(defaultDbAlias);
                trans = conn.BeginTransaction(IsolationLevel.RepeatableRead);
                var secuencia = await ExecuteQWithResultAsync("Q01", () => ExecuteQ01LockConsecutivoAsync(conn, trans, request.IdPlantilla));
                qEnEjecucion = "revalidate-da-template";
                var seleccionVigente = await _selectorPlantilla.RevalidarPlantillaPredeterminadaPorDireccionAsync(
                    defaultDbAlias, DireccionPlantillaRadicacion.Entrante, request.IdPlantilla, conn, trans, diagnosticoPersistencia);
                if (!seleccionVigente.success || seleccionVigente.data is null)
                {
                    diagnosticoPersistencia.Capture("revalidate-da-template", null);
                    try { trans.Rollback(); }
                    catch (Exception secundaria) { diagnosticoPersistencia.CaptureSecondary("rollback-radicacion", secundaria); }
                    return new AppResponses<RegistrarRadicacionEntranteResponseDto>
                    {
                        success = false, message = seleccionVigente.message,
                        data = null!, errors = seleccionVigente.errors, meta = seleccionVigente.meta
                    };
                }
                if (!string.Equals(seleccionVigente.data.Nombre_Plantilla_Radicado, estructuraPlantilla.Nombre_Plantilla_Radicado, StringComparison.Ordinal))
                {
                    diagnosticoPersistencia.Capture("revalidate-da-template", null);
                    try { trans.Rollback(); }
                    catch (Exception secundaria) { diagnosticoPersistencia.CaptureSecondary("rollback-radicacion", secundaria); }
                    const string mensaje = "La configuración de la plantilla cambió desde la prevalidación.";
                    return new AppResponses<RegistrarRadicacionEntranteResponseDto>
                    {
                        success = false, message = mensaje, data = null!,
                        errors = [new AppError { Code = "PLANTILLA_RADICACION_DEFAULT_NOT_FOUND", UserMessage = mensaje, Message = mensaje, Type = "Validation" }],
                        meta = new AppMeta { Status = "ERROR", Metadata = new Dictionary<string, object?>
                        {
                            ["Stage"] = "validation", ["Operation"] = "revalidate-da-template",
                            ["TechnicalCode"] = "PLANTILLA_METADATA_CAMBIO", ["TechnicalDetail"] = mensaje
                        }}
                    };
                }
                estructuraPlantilla = seleccionVigente.data;
                qEnEjecucion = "ACTIVO";
                if (decision.EjecutaQ08 && await ExclusionActivoRadicacion.BloquearPlantillaYConsultarActivoAsync(
                    conn, trans, request.IdPlantilla, idUsuarioRadicador))
                {
                    trans.Rollback();
                    const string mensaje = "Finaliza o envia a pendiente el radicado activo antes de iniciar una nueva radicacion.";
                    return new AppResponses<RegistrarRadicacionEntranteResponseDto>
                    {
                        success = false, message = mensaje, data = null!,
                        errors = [new AppError { Code = "RADICACION_REGISTRO_ACTIVE_EXISTS", UserMessage = mensaje,
                            Message = mensaje, Type = "Validation", Field = "estado" }],
                        meta = new AppMeta { Status = "ERROR", Metadata = new Dictionary<string, object?>
                        {
                            ["Stage"] = "validation", ["Operation"] = "validar-activo-radicacion",
                            ["TechnicalCode"] = "RADICACION_ACTIVO_EXISTENTE",
                            ["TechnicalDetail"] = "Existe al menos un estado activo del mismo radicador y plantilla."
                        }}
                    };
                }

                var nuevoConsecutivo = secuencia.ConsecutivoRad + 1;
                var nuevoConsecutivoCodBarra = secuencia.ConsecutivoCodBarra + 1;
                var idAreaRadicado = ResolveIdAreaRemitDestInterno(request, parametrosBackendResult);
                var consecutivoRadicadoTexto = SolicitaCuerpoRadicado(idAreaRadicado, request.IdPlantilla, nuevoConsecutivo.ToString());
                var consecutivoCodBarraTexto = SolicitaCuerpoRadicado(idAreaRadicado, request.IdPlantilla, nuevoConsecutivoCodBarra.ToString());
                request.tipoModuloRadicacion = tipoModuloRadicacion;

                await ExecuteQAsync("Q02", () => ExecuteQ02UpdateConsecutivoAsync(conn, trans, request.IdPlantilla, nuevoConsecutivo, nuevoConsecutivoCodBarra));
                var idRadicadoPlantilla = await ExecuteQWithResultAsync("Q03", () => InsertarRegistroPlantillaAsync(
                    conn,
                    trans,
                    nombreTablaPlantilla,
                    request,
                    camposDinamicosPlantilla,
                    parametrosBackendResult,
                    idUsuarioRadicador,
                    consecutivoRadicadoTexto,
                    consecutivoCodBarraTexto));
                await ExecuteQAsync("Q04", () => InsertarRelacionesRadicadosAsync(conn, trans, request, idRadicadoPlantilla, consecutivoRadicadoTexto));
                await ExecuteQAsync("Q05", () => InsertarRegistroGeneralAsync(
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
                    idRespuesta = await ExecuteQWithResultAsync("Q06", () => InsertarSolicitudRespuestaAsync(
                        conn,
                        trans,
                        request,
                        parametrosBackendResult,
                        idUsuarioRadicador,
                        idUsuarioGestion,
                        idRadicadoPlantilla,
                        consecutivoRadicadoTexto));
                    await ExecuteQAsync("Q07", () => InsertarAuditoriaInicialRespuestaAsync(
                        conn,
                        trans,
                        idRespuesta,
                        idUsuarioRadicador,
                        idUsuarioGestion,
                        ipUsuario,
                        moduloRegistro,
                        parametrosBackendResult.RemitDestInterno.Login_Usuario,
                        ValoresInternosAltaRadicacion.ObtenerFechaOperativa(parametrosBackendResult),
                        consecutivoRadicadoTexto,
                        nombreTablaPlantilla));
                }
                var idEstadoRadicado = 0;
                int? direccionPersistida = null;
                int? idTramitePersistido = null;
                if (decision.EjecutaQ08)
                {
                    var estadoInsertado = await ExecuteQWithResultAsync("Q08", () => InsertarEstadoInicialRadicacionAsync(
                        conn,
                        trans,
                        request,
                        parametrosBackendResult,
                        estructuraPlantilla,
                        idUsuarioRadicador,
                        idRadicadoPlantilla,
                        nuevoConsecutivo,
                        consecutivoRadicadoTexto));
                    idEstadoRadicado = estadoInsertado.IdEstado;
                    direccionPersistida = estadoInsertado.Direccion;
                    idTramitePersistido = estadoInsertado.IdTramite;
                }

                if (decision.EjecutaQ09)
                {
                    await ExecuteQAsync("Q09", () => ExecuteQ09InsertPqrAsync(conn, trans, request, idUsuarioRadicador, idRadicadoPlantilla, nuevoConsecutivo));
                }

                // Preparar la proyección antes del commit: un fallo de preparación no oculta un alta ya confirmada.
                var respuestaConfirmada = new AppResponses<RegistrarRadicacionEntranteResponseDto>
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
                        PlantillaId = request.IdPlantilla,
                        TipoPlantillaId = direccionPersistida,
                        EstadoActual = idEstadoRadicado > 0 ? 0 : null,
                        ContextoDocumental = idEstadoRadicado > 0 ? new RadicacionPendienteContextoDocumentalDto
                        {
                            IdTipoTramite = idTramitePersistido > 0 ? idTramitePersistido : null,
                            IdGabinete = citaEstructuraTipoDoEntrante.id_gabinete,
                            NombreGabinete = citaEstructuraTipoDoEntrante.nombre_gabinete_workflow,
                            NombreTramite = citaEstructuraTipoDoEntrante.nombre_tramite ?? citaEstructuraTipoDoEntrante.Descripcion_Doc,
                            UtilEstadoPendienteRad = estructuraPlantilla.util_estado_pendiente_rad == 1,
                            IdRutaWorkflowConfigurada = citaEstructuraTipoDoEntrante.id_ruta > 0 ? citaEstructuraTipoDoEntrante.id_ruta : null
                        } : null,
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
                diagnosticoPersistencia.AttemptCommit();
                trans.Commit();
                diagnosticoPersistencia.ConfirmCommit();
                return respuestaConfirmada;
            }
            catch (Exception ex)
            {
                diagnosticoPersistencia.Capture(qEnEjecucion, ex);
                try { trans?.Rollback(); }
                catch (Exception secundaria) { diagnosticoPersistencia.CaptureSecondary("rollback-radicacion", secundaria); }
                return CrearRespuestaFalloPersistencia(qEnEjecucion);
            }
            finally
            {
                try { trans?.Dispose(); }
                catch (Exception secundaria) { diagnosticoPersistencia.CaptureSecondary("dispose-transaction-radicacion", secundaria); }
                try { conn?.Dispose(); }
                catch (Exception secundaria) { diagnosticoPersistencia.CaptureSecondary("dispose-connection-radicacion", secundaria); }
            }
        }

        /// <summary>Conserva el fallo funcional del repositorio anterior sin incluir mensajes ni datos del proveedor.</summary>
        /// <param name="paso">Etapa interna capturada en el alta transaccional.</param>
        /// <returns>Respuesta fallida con código y mensaje controlados de la etapa.</returns>
        private static AppResponses<RegistrarRadicacionEntranteResponseDto> CrearRespuestaFalloPersistencia(string paso)
        {
            var codigo = "RAD_TXN_" + paso;
            var mensaje = "Fallo transaccional " + codigo;
            return new AppResponses<RegistrarRadicacionEntranteResponseDto>
            {
                success = false, message = mensaje, data = null!,
                errors = [new AppError { Code = codigo, Field = codigo, Message = mensaje, UserMessage = "No fue posible completar el registro de radicacion.", Type = "Technical" }]
            };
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
        /// <summary>Ejecuta la escritura transaccional InsertarRegistroPlantilla con campos y valores permitidos de Radicacion.</summary>
        /// <param name="conn">Conexion DA abierta de la transaccion del alta.</param>
        /// <param name="trans">Transaccion DA que confirma o revierte la escritura.</param>
        /// <param name="tablaPlantilla">Nombre validado de la tabla de la plantilla.</param>
        /// <param name="request">Solicitud canonica del documento que se registra.</param>
        /// <param name="camposDinamicosPlantilla">Campos autorizados de la plantilla documental.</param>
        /// <param name="parametrosBackendResult">Identidades, configuracion e instante operativo resueltos en servidor.</param>
        /// <param name="idUsuarioRadicador">Radicador relacionado con el actor autenticado.</param>
        /// <param name="consecutivoRadTexto">Consecutivo definitivo generado por backend.</param>
        /// <param name="consecutivoCodBarraTexto">Codigo de barras generado en la misma transaccion.</param>
        /// <returns>Identificador o resultado funcional del registro, conforme al contrato de esta etapa.</returns>
        private async Task<int> InsertarRegistroPlantillaAsync(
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
                var buildResult = _registroPlantillaBuilder.ConstruirRegistroPlantilla(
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
                throw new InvalidOperationException($"InsertarRegistroPlantillaAsync fallo: {ex.Message}", ex);
            }
        }

        /// <summary>Revalida referencias dentro de la transacción e inserta cada vínculo único con el consecutivo completo del nuevo padre.</summary>
        /// <param name="conn">Conexión DA de la transacción del alta.</param>
        /// <param name="trans">Transacción que confirma o revierte documento, relaciones y consecutivos.</param>
        /// <param name="request">Solicitud canónica con referencias de hijos existentes.</param>
        /// <param name="idRadicadoPlantilla">Identidad recién insertada del documento padre.</param>
        /// <param name="consecutivoPadre">Consecutivo completo definitivo del padre, distinto del contador numérico.</param>
        /// <returns>Tarea completada al escribir todos los vínculos; propaga un fallo para revertir el alta DA.</returns>
        private static async Task InsertarRelacionesRadicadosAsync(
            IDbConnection conn,
            IDbTransaction trans,
            RegistrarRadicacionEntranteRequestDto request,
            int idRadicadoPlantilla,
            string consecutivoPadre)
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

                foreach (var grupo in relacionesHijo.OrderBy(r => r.consecutivoRelacionadohijo, StringComparer.Ordinal).GroupBy(r => r.consecutivoRelacionadohijo, StringComparer.Ordinal))
                {
                    var lectura = await ConsultarIdentidadRelacionadaEnConexionAsync(conn, trans, grupo.Key);
                    var relacionado = lectura.data;
                    if (!lectura.success || relacionado == null || grupo.Any(r =>
                        r.idplantillahijo > 0 && r.idplantillahijo != relacionado.idplantillahijo ||
                        r.idregistroradicadohijo > 0 && r.idregistroradicadohijo != relacionado.idregistroradicadohijo))
                        throw new InvalidOperationException("La identidad del radicado relacionado cambió o no puede confirmarse.");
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
                    AddFirstExistingColumn(columnasTabla, columnas, parametros, relacionado.idregistroradicadohijo,
                        "ID_RADICADO_PLANTILLA_HIJO");
                    AddFirstExistingColumn(columnasTabla, columnas, parametros, relacionado.idplantillahijo,
                        "ID_PLANTILLA_RADICACION_HIJO");

                    if (columnas.Count != 6)
                    {
                        throw new InvalidOperationException("Faltan columnas obligatorias de la relación de radicados.");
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
                throw new InvalidOperationException("No se pudo confirmar la relación de radicados en Q04.", ex);
            }
        }
        /// <summary>Ejecuta la escritura transaccional InsertarRegistroGeneral con campos y valores permitidos de Radicacion.</summary>
        /// <param name="conn">Conexion DA abierta de la transaccion del alta.</param>
        /// <param name="trans">Transaccion DA que confirma o revierte la escritura.</param>
        /// <param name="idPlantilla">Contexto persistido de Radicacion que participa en esta escritura.</param>
        /// <param name="idRadicadoPlantilla">Identificador de la fila documental ya registrada.</param>
        /// <param name="nombrePlantilla">Nombre validado de la tabla documental.</param>
        /// <param name="consecutivoRadTexto">Consecutivo definitivo generado por backend.</param>
        /// <param name="consecutivoCodBarraTexto">Codigo de barras generado en la misma transaccion.</param>
        /// <returns>Tarea completada cuando la escritura de la etapa se realizo; un fallo revierte la transaccion.</returns>
        private async Task InsertarRegistroGeneralAsync(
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
                var buildResult = _registroGeneralBuilder.ConstruirRegistroGeneral(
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
                throw new InvalidOperationException($"InsertarRegistroGeneralAsync fallo: {ex.Message}", ex);
            }
        }

        /// <summary>Ejecuta la escritura transaccional InsertarSolicitudRespuesta con campos y valores permitidos de Radicacion.</summary>
        /// <param name="conn">Conexion DA abierta de la transaccion del alta.</param>
        /// <param name="trans">Transaccion DA que confirma o revierte la escritura.</param>
        /// <param name="request">Solicitud canonica del documento que se registra.</param>
        /// <param name="parametrosBackendResult">Identidades, configuracion e instante operativo resueltos en servidor.</param>
        /// <param name="idUsuarioRadicador">Radicador relacionado con el actor autenticado.</param>
        /// <param name="idUsuarioGestion">Actor Gestion autenticado de la operacion.</param>
        /// <param name="idRadicadoPlantilla">Identificador de la fila documental ya registrada.</param>
        /// <param name="radicadoTexto">Consecutivo persistido del documento.</param>
        /// <returns>Identificador o resultado funcional del registro, conforme al contrato de esta etapa.</returns>
        private async Task<int> InsertarSolicitudRespuestaAsync(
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
                var buildResult = _registroSolicitudRespuestaBuilder.ConstruirSolicitudRespuesta(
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
                throw new InvalidOperationException($"InsertarSolicitudRespuestaAsync fallo: {ex.Message}", ex);
            }
        }

        /// <summary>Ejecuta la escritura transaccional InsertarAuditoriaInicialRespuesta con campos y valores permitidos de Radicacion.</summary>
        /// <param name="conn">Conexion DA abierta de la transaccion del alta.</param>
        /// <param name="trans">Transaccion DA que confirma o revierte la escritura.</param>
        /// <param name="idRespuesta">Solicitud de respuesta ya insertada.</param>
        /// <param name="idUsuarioRadicador">Radicador relacionado con el actor autenticado.</param>
        /// <param name="idUsuarioGestion">Actor Gestion autenticado de la operacion.</param>
        /// <param name="ipUsuario">Origen de la operacion para auditoria.</param>
        /// <param name="moduloRegistro">Modulo tecnico de auditoria de Radicacion.</param>
        /// <param name="userOper">Login autenticado registrado en auditoria.</param>
        /// <param name="fechaOperativa">Instante local compartido por las escrituras de esta alta.</param>
        /// <param name="consecutivoRadicado">Consecutivo del documento descrito por la auditoria.</param>
        /// <param name="nombrePlantilla">Nombre validado de la tabla documental.</param>
        /// <returns>Tarea completada cuando la escritura de la etapa se realizo; un fallo revierte la transaccion.</returns>
        private async Task InsertarAuditoriaInicialRespuestaAsync(
            IDbConnection conn,
            IDbTransaction trans,
            int idRespuesta,
            int idUsuarioRadicador,
            int idUsuarioGestion,
            string ipUsuario,
            string moduloRegistro,
            string userOper,
            DateTime fechaOperativa,
            string consecutivoRadicado,
            string nombrePlantilla)
        {
            try
            {
                var columnasTabla = await CargarColumnasTablaAsync(conn, trans, "ra_log_respuesta_radicado");
                var columnas = new List<string>();
                var parametros = new DynamicParameters();
                var buildResult = _registroLogRespuestalBuilder.ConstruirAuditoriaInicialRespuesta(
                    idRespuesta,
                    idUsuarioRadicador,
                    idUsuarioGestion,
                    ipUsuario,
                    moduloRegistro,
                    userOper,
                    fechaOperativa,
                    consecutivoRadicado,
                    nombrePlantilla);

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
                    throw new InvalidOperationException("No existen campos de auditoria compatibles para completar Q07.");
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
                throw new InvalidOperationException($"InsertarAuditoriaInicialRespuestaAsync fallo: {ex.Message}", ex);
            }
        }
        /// <summary>Ejecuta la escritura transaccional InsertarEstadoInicialRadicacion con campos y valores permitidos de Radicacion.</summary>
        /// <param name="conn">Conexion DA abierta de la transaccion del alta.</param>
        /// <param name="trans">Transaccion DA que confirma o revierte la escritura.</param>
        /// <param name="request">Solicitud canonica del documento que se registra.</param>
        /// <param name="parametrosBackendResult">Identidades, configuracion e instante operativo resueltos en servidor.</param>
        /// <param name="plantilla">Configuracion backend de la plantilla.</param>
        /// <param name="idUsuarioRadicador">Radicador relacionado con el actor autenticado.</param>
        /// <param name="idRadicadoPlantilla">Identificador de la fila documental ya registrada.</param>
        /// <param name="consecutivo">Numero consecutivo generado para el registro.</param>
        /// <param name="consecutivoRadicadoTexto">Consecutivo completo generado por backend.</param>
        /// <returns>Identificador insertado y valores de trámite y dirección realmente incluidos en el INSERT; nulos cuando la columna no existe.</returns>
        private async Task<(int IdEstado, int? Direccion, int? IdTramite)> InsertarEstadoInicialRadicacionAsync(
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
                var buildResult = _registroEstadoIniciallBuilder.ConstruirEstadoInicialRadicacion(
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
                    return (0, null, null);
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
                return (idEstadoRadicado ?? 0,
                    LeerEnteroEstadoInsertado(parametros, "tipo_plantilla_radicado"),
                    LeerEnteroEstadoInsertado(parametros, "tipo_doc_entrante_id_Tipo_Doc_Entrante"));
            }
            catch (Exception ex)
            {
                throw new InvalidOperationException($"InsertarEstadoInicialRadicacionAsync fallo: {ex.Message}", ex);
            }
        }

        /// <summary>Lee un valor entero de los parámetros efectivamente incluidos en Q08, sin sustituir columnas ausentes.</summary>
        /// <param name="parametros">Parámetros utilizados para insertar el estado dentro de la transacción.</param>
        /// <param name="columna">Nombre de columna canónica cuya presencia se debe acreditar.</param>
        /// <returns>Valor insertado o nulo si la columna no fue incluida.</returns>
        private static int? LeerEnteroEstadoInsertado(DynamicParameters parametros, string columna)
        {
            var nombre = GetParamName(columna);
            return parametros.ParameterNames.Contains(nombre) ? parametros.Get<int?>(nombre) : null;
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
