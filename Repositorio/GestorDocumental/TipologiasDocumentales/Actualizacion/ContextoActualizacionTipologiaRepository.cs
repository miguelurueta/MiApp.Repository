using System.Data;
using System.Globalization;
using System.Text.RegularExpressions;
using MiApp.Models.Models.GestorDocumental.TipologiasDocumentales.Actualizacion;
using MiApp.Repository.DataAccess;
using MySql.Data.MySqlClient;

namespace MiApp.Repository.Repositorio.GestorDocumental.TipologiasDocumentales.Actualizacion;

/// <summary>Acredita actor y contexto de escritura con consultas bloqueadas, sin reutilizar políticas de terminación.</summary>
public interface IContextoActualizacionTipologiaRepository
{
    /// <summary>Resuelve el radicado autorizado al radicador relacionado con Gestión y exige un candidato único.</summary>
    /// <param name="actor">Identidad y aliases obtenidos del principal autenticado.</param>
    /// <param name="radicado">Referencia solicitada que debe existir para ese radicador.</param>
    /// <param name="tipo">Dirección opcional entrante/saliente que no concede autoridad.</param>
    /// <param name="conexion">Conexión al alias documental del actor.</param>
    /// <param name="transaccion">Transacción recibida que conserva las relaciones bloqueadas.</param>
    /// <param name="cancelacion">Cancelación comprobada alrededor de las lecturas.</param>
    /// <returns>Trámite, dirección y gabinete canónicos, sin crear relaciones ausentes.</returns>
    /// <exception cref="FalloActualizacionTipologiaException">Acceso denegado, ausencia, multiplicidad o consulta no acreditable.</exception>
    Task<ContextoAutorizadoTipologia> ResolverContextoRadicacionAsync(ActorActualizacionTipologia actor, string radicado,
        string? tipo, IDbConnection conexion, IDbTransaction transaccion, CancellationToken cancelacion);

    /// <summary>Resuelve una tarea activa del propietario efectivo, tanto seleccionada como sin seleccionar.</summary>
    /// <param name="actor">Identidad Workflow relacionada con Gestión y alias autenticados.</param>
    /// <param name="idTarea">Tarea solicitada; la ruta se obtiene de inicio_tareas_workflow.</param>
    /// <param name="conexionDocumental">Conexión documental del actor.</param>
    /// <param name="transaccionDocumental">Transacción documental recibida.</param>
    /// <param name="conexionWorkflow">Conexión al alias Workflow acreditado por servidor.</param>
    /// <param name="transaccionWorkflow">Transacción Workflow de lectura que conserva las relaciones bloqueadas.</param>
    /// <param name="cancelacion">Cancelación comprobada alrededor de las lecturas.</param>
    /// <returns>Contexto canónico con tarea, ruta, radicado, gabinete, trámite y dirección.</returns>
    /// <exception cref="FalloActualizacionTipologiaException">Actor ajeno, estado incompatible, referencias ambiguas o fallo de consulta.</exception>
    Task<ContextoAutorizadoTipologia> ResolverContextoWorkflowAsync(ActorActualizacionTipologia actor, long idTarea,
        IDbConnection conexionDocumental, IDbTransaction transaccionDocumental,
        IDbConnection conexionWorkflow, IDbTransaction transaccionWorkflow, CancellationToken cancelacion);
}

/// <summary>Reutiliza las relaciones de identidad, tarea y configuración existentes mediante la transacción del nuevo caso de uso.</summary>
public sealed class ContextoActualizacionTipologiaRepository : IContextoActualizacionTipologiaRepository
{
    private readonly IDapperCrudEngine _motor;
    private const string Operacion = "AutorizarActualizacionTipologia";
    private static readonly Regex Identificador = new(@"\A[A-Za-z_][A-Za-z0-9_]{0,63}\z", RegexOptions.CultureInvariant, TimeSpan.FromMilliseconds(100));

    /// <summary>Recibe el motor existente sin modificar consultas públicas, bandejas ni almacenamiento.</summary>
    /// <param name="motor">Motor de lectura sobre conexiones/transacciones recibidas.</param>
    public ContextoActualizacionTipologiaRepository(IDapperCrudEngine motor) { _motor = motor; }

    /// <summary>Comprueba la relación del radicador y selecciona solo un candidato autorizado del radicado y dirección.</summary>
    /// <param name="actor">Actor extraído de JWT.</param>
    /// <param name="radicado">Radicado solicitado.</param>
    /// <param name="tipo">Dirección opcional normalizada.</param>
    /// <param name="conexion">Conexión documental recibida.</param>
    /// <param name="transaccion">Transacción recibida.</param>
    /// <param name="cancelacion">Cancelación comprobada.</param>
    /// <returns>Contexto de Radicación acreditado.</returns>
    /// <exception cref="FalloActualizacionTipologiaException">No se acredita el actor/contexto o falla una lectura.</exception>
    /// <exception cref="OperationCanceledException">Cancelación propagada.</exception>
    public async Task<ContextoAutorizadoTipologia> ResolverContextoRadicacionAsync(ActorActualizacionTipologia actor, string radicado,
        string? tipo, IDbConnection conexion, IDbTransaction transaccion, CancellationToken cancelacion)
    {
        try
        {
            ValidarActorTransaccion(actor, "RADICACION", conexion, transaccion);
            if (string.IsNullOrWhiteSpace(radicado) || radicado.Length > 60 || tipo is not (null or "entrante" or "saliente"))
                throw CrearRechazo("TIPDOC-UPD-REQUEST-INVALID");
            await ComprobarTablasTransaccionalesAsync(["remit_dest_interno", "ra_rad_estados_modulo_radicacion", "tipo_doc_entrante"],
                conexion, transaccion, cancelacion).ConfigureAwait(false);
            await ComprobarRelacionGestionAsync(actor, conexion, transaccion, cancelacion).ConfigureAwait(false);
            var filtros = new Dictionary<string, object>
            { ["r.consecutivo_radicado"] = radicado.Trim(), ["r.id_usuario_radicado"] = actor.UsuarioModuloId };
            var candidatos = await ConsultarContextoAsync<RadicacionContextoTipologiaRow>(new()
            {
                TableName = "ra_rad_estados_modulo_radicacion r",
                RawSelect = "r.consecutivo_radicado AS Radicado, r.id_usuario_radicado AS IdUsuario, r.tipo_doc_entrante_id_Tipo_Doc_Entrante AS IdTramite, t.tipo_tramite_entrante_saliente AS Direccion, t.nombre_gabinete_workflow AS NombreGabinete",
                Joins = ["LEFT JOIN tipo_doc_entrante t ON t.id_Tipo_Doc_Entrante = r.tipo_doc_entrante_id_Tipo_Doc_Entrante"],
                Filters = filtros
            }, conexion, transaccion, cancelacion).ConfigureAwait(false);
            if (candidatos.Count == 0)
            {
                var existencia = await ConsultarContextoAsync<RadicacionContextoTipologiaRow>(new()
                {
                    TableName = "ra_rad_estados_modulo_radicacion", RawSelect = "id_usuario_radicado AS IdUsuario",
                    Filters = new() { ["consecutivo_radicado"] = radicado.Trim() }
                }, conexion, transaccion, cancelacion).ConfigureAwait(false);
                if (existencia.Any(x => x.IdUsuario == actor.UsuarioModuloId)) throw CrearRechazo("TIPDOC-UPD-CONFIGURATION-INVALID");
                throw CrearRechazo(existencia.Count == 0 ? "TIPDOC-UPD-CONTEXT-NOT-FOUND" : "TIPDOC-UPD-ACCESS-DENIED");
            }
            if (candidatos.Any(candidato => candidato.IdUsuario != actor.UsuarioModuloId || candidato.IdTramite is not > 0
                || candidato.Direccion is not (1 or 2) || !EsIdentificador(candidato.NombreGabinete)
                || !string.Equals(candidato.Radicado?.Trim(), radicado.Trim(), StringComparison.OrdinalIgnoreCase)))
                throw CrearRechazo("TIPDOC-UPD-CONFIGURATION-INVALID");
            var elegibles = candidatos.Where(x => tipo is null || x.Direccion == (tipo == "entrante" ? 1 : 2)).ToArray();
            if (elegibles.Length == 0) throw CrearRechazo("TIPDOC-UPD-CONTEXT-NOT-FOUND");
            if (elegibles.Length != 1) throw CrearRechazo("TIPDOC-UPD-CONTEXT-AMBIGUOUS");
            var candidato = elegibles[0];
            return new()
            {
                Contexto = "RADICACION", Radicado = candidato.Radicado!.Trim(), NombreGabinete = candidato.NombreGabinete!,
                IdTramite = candidato.IdTramite.Value, EsEntrante = candidato.Direccion == 1
            };
        }
        catch (OperationCanceledException) { throw; }
        catch (FalloActualizacionTipologiaException) { throw; }
        catch (Exception causa) { throw CrearFalloConsulta(causa); }
    }

    /// <summary>Comprueba relaciones Gestión/Workflow, ruta/actividad y propietario efectivo antes de resolver gabinete y trámite.</summary>
    /// <param name="actor">Actor Workflow del principal autenticado.</param>
    /// <param name="idTarea">Identidad positiva de la tarea.</param>
    /// <param name="conexionDocumental">Conexión documental recibida.</param>
    /// <param name="transaccionDocumental">Transacción documental recibida.</param>
    /// <param name="conexionWorkflow">Conexión Workflow recibida.</param>
    /// <param name="transaccionWorkflow">Transacción Workflow recibida.</param>
    /// <param name="cancelacion">Cancelación comprobada.</param>
    /// <returns>Contexto acreditado sin requisitos de conector o terminación.</returns>
    /// <exception cref="FalloActualizacionTipologiaException">No se acredita acceso, configuración o consulta.</exception>
    /// <exception cref="OperationCanceledException">Cancelación propagada.</exception>
    public async Task<ContextoAutorizadoTipologia> ResolverContextoWorkflowAsync(ActorActualizacionTipologia actor, long idTarea,
        IDbConnection conexionDocumental, IDbTransaction transaccionDocumental,
        IDbConnection conexionWorkflow, IDbTransaction transaccionWorkflow, CancellationToken cancelacion)
    {
        try
        {
            ValidarActorTransaccion(actor, "WORKFLOW", conexionDocumental, transaccionDocumental);
            ValidarActorTransaccion(actor, "WORKFLOW", conexionWorkflow, transaccionWorkflow);
            if (idTarea <= 0 || string.IsNullOrWhiteSpace(actor.AliasWorkflow)) throw CrearRechazo("TIPDOC-UPD-ACCESS-DENIED");
            await ComprobarTablasTransaccionalesAsync(["remit_dest_interno", "tipo_doc_entrante"],
                conexionDocumental, transaccionDocumental, cancelacion).ConfigureAwait(false);
            await ComprobarTablasTransaccionalesAsync(["usuario_workflow", "grupos_workflow", "rutas_workflow", "inicio_tareas_workflow",
                "estados_tarea_workflow", "listado_actividades_workflow", "actividades_generales_workflow", "configuracion_listado_ruta", "configuracion_gabinete"],
                conexionWorkflow, transaccionWorkflow, cancelacion).ConfigureAwait(false);
            await ComprobarRelacionGestionAsync(actor, conexionDocumental, transaccionDocumental, cancelacion).ConfigureAwait(false);
            var identidades = await ConsultarContextoAsync<IdentidadWorkflowTipologiaRow>(new()
            {
                TableName = "usuario_workflow u",
                RawSelect = "u.idU_suario AS IdUsuario, g.Id_Grupo AS IdGrupo, u.Grupos_Workflow_Rutas_Workflow_id_Ruta AS IdRuta, g.id_Actividad AS IdActividad, g.Estado_Grupo AS EstadoGrupo, rw.Estado_Ruta AS EstadoRuta, rw.Nombre_Ruta AS NombreRuta",
                Joins = [
                    "LEFT JOIN grupos_workflow g ON g.Id_Grupo = u.Grupos_Workflow_Id_Grupo AND g.Rutas_Workflow_id_Ruta = u.Grupos_Workflow_Rutas_Workflow_id_Ruta",
                    "LEFT JOIN rutas_workflow rw ON rw.id_Ruta = u.Grupos_Workflow_Rutas_Workflow_id_Ruta"
                ],
                Filters = new() { ["u.Relacion_Gestion"] = actor.UsuarioGestionId }, Limit = 2
            }, conexionWorkflow, transaccionWorkflow, cancelacion).ConfigureAwait(false);
            if (identidades.Count == 0) throw CrearRechazo("TIPDOC-UPD-ACCESS-DENIED");
            if (identidades.Count != 1) throw CrearRechazo("TIPDOC-UPD-CONFIGURATION-INVALID");
            var identidad = identidades[0];
            if (identidad.IdUsuario != actor.UsuarioModuloId) throw CrearRechazo("TIPDOC-UPD-ACCESS-DENIED");
            if (identidad.IdGrupo is not > 0 || identidad.IdRuta is not > 0 || identidad.IdActividad is not > 0
                || identidad.EstadoGrupo is not 1 || identidad.EstadoRuta is not 1 || !EsIdentificador(identidad.NombreRuta)
                || ("DAT_ADIC_TAR" + identidad.NombreRuta).Length > 64) throw CrearRechazo("TIPDOC-UPD-CONFIGURATION-INVALID");
            var inicios = await ConsultarContextoAsync<TareaWorkflowTipologiaRow>(new()
            {
                TableName = "inicio_tareas_workflow", RawSelect = "id_Tarea AS IdTarea, Rutas_Workflow_id_Ruta AS IdRuta",
                Filters = new() { ["id_Tarea"] = idTarea }, Limit = 2
            }, conexionWorkflow, transaccionWorkflow, cancelacion).ConfigureAwait(false);
            if (inicios.Count == 0) throw CrearRechazo("TIPDOC-UPD-CONTEXT-NOT-FOUND");
            if (inicios.Count != 1 || inicios[0].IdTarea != idTarea || inicios[0].IdRuta is not > 0) throw CrearRechazo("TIPDOC-UPD-CONFIGURATION-INVALID");
            if (inicios[0].IdRuta != identidad.IdRuta) throw CrearRechazo("TIPDOC-UPD-ACCESS-DENIED");
            var tareas = await ConsultarContextoAsync<TareaWorkflowTipologiaRow>(new()
            {
                TableName = "estados_tarea_workflow e",
                RawSelect = "e.id_Estado AS IdEstado, e.Inicio_Tareas_Workflow_id_Tarea AS IdTarea, e.Inicio_Tareas_Workflow_Rutas_Workflow_id_Ruta AS IdRuta, e.Id_Actividad AS IdActividad, e.Id_Usuario AS IdUsuarioDirecto, e.ID_USUARIO_WORKFLOW_FLUJO_TRABAJO AS IdUsuarioFlujo, e.ESTADO_TAREA AS Estado, e.ESTADO_ACTIVIDA_MODULO_RAD AS EstadoActividadRadicacion, e.FECHA_FIN AS FechaFin, e.FECHA_SELECCION AS FechaSeleccion, ag.Tipo_Actividad AS TipoActividad",
                Joins = [
                    "LEFT JOIN listado_actividades_workflow a ON a.Id_Actividad = e.Id_Actividad AND a.Rutas_Workflow_id_Ruta = e.Inicio_Tareas_Workflow_Rutas_Workflow_id_Ruta",
                    "LEFT JOIN actividades_generales_workflow ag ON ag.Id_Actividad_General = a.Actividades_Generales_Workflow_Id_Actividad_General"
                ],
                Filters = new() { ["e.Inicio_Tareas_Workflow_id_Tarea"] = idTarea, ["e.ESTADO_TAREA"] = 0 },
                RawConditions = ["AND e.FECHA_FIN IS NULL"], Limit = 2
            }, conexionWorkflow, transaccionWorkflow, cancelacion).ConfigureAwait(false);
            if (tareas.Count == 0) throw CrearRechazo("TIPDOC-UPD-CONTEXT-NOT-FOUND");
            if (tareas.Count != 1) throw CrearRechazo("TIPDOC-UPD-CONTEXT-AMBIGUOUS");
            var tarea = tareas[0];
            ComprobarPropietarioTarea(tarea, identidad, idTarea);
            var campos = await ConsultarContextoAsync<CampoTramiteTipologiaRow>(new()
            {
                TableName = "configuracion_listado_ruta", RawSelect = "Nombre_Campo AS Nombre",
                Filters = new() { ["Rutas_Workflow_id_Ruta"] = identidad.IdRuta.Value, ["campo_tramite"] = 1 }, Limit = 2
            }, conexionWorkflow, transaccionWorkflow, cancelacion).ConfigureAwait(false);
            if (campos.Count != 1 || !EsIdentificador(campos[0].Nombre)) throw CrearRechazo("TIPDOC-UPD-CONFIGURATION-INVALID");
            await ComprobarTablasTransaccionalesAsync(["DAT_ADIC_TAR" + identidad.NombreRuta],
                conexionWorkflow, transaccionWorkflow, cancelacion).ConfigureAwait(false);
            var datos = await ConsultarContextoAsync<DatosTareaTipologiaRow>(new()
            {
                TableName = "DAT_ADIC_TAR" + identidad.NombreRuta,
                RawSelect = "RADICADO AS Radicado, ID_GABINETE AS IdGabinete, estado_modulo_radicado AS EstadoModuloRadicado, " + campos[0].Nombre + " AS NombreTramite",
                Filters = new() { ["INICIO_TAREAS_WORKFLOW_ID_TAREA"] = idTarea }, Limit = 2
            }, conexionWorkflow, transaccionWorkflow, cancelacion).ConfigureAwait(false);
            if (datos.Count != 1 || datos[0].IdGabinete is not > 0 || string.IsNullOrWhiteSpace(datos[0].Radicado)
                || datos[0].Radicado!.Trim().Length > 60 || string.IsNullOrWhiteSpace(datos[0].NombreTramite)
                || datos[0].EstadoModuloRadicado is not (0 or 1)) throw CrearRechazo("TIPDOC-UPD-CONFIGURATION-INVALID");
            if (datos[0].EstadoModuloRadicado != 0 && !string.Equals(tarea.TipoActividad, "ENLASE", StringComparison.OrdinalIgnoreCase))
                throw CrearRechazo("TIPDOC-UPD-ACCESS-DENIED");
            var gabinetes = await ConsultarContextoAsync<GabineteRegistradoTipologiaRow>(new()
            {
                TableName = "configuracion_gabinete", RawSelect = "id_Gabinete AS Id, Nombre_Gabinete AS Nombre",
                Filters = new() { ["id_Gabinete"] = datos[0].IdGabinete!.Value }, Limit = 2
            }, conexionWorkflow, transaccionWorkflow, cancelacion).ConfigureAwait(false);
            if (gabinetes.Count != 1 || gabinetes[0].Id != datos[0].IdGabinete || !EsIdentificador(gabinetes[0].Nombre))
                throw CrearRechazo("TIPDOC-UPD-CONFIGURATION-INVALID");
            var tramite = await ResolverTramiteWorkflowAsync(datos[0].NombreTramite!, conexionDocumental, transaccionDocumental, cancelacion).ConfigureAwait(false);
            return new()
            {
                Contexto = "WORKFLOW", Radicado = datos[0].Radicado!.Trim(), NombreGabinete = gabinetes[0].Nombre!,
                IdTramite = tramite.IdTramite, EsEntrante = tramite.Direccion == 1,
                IdTareaWorkflow = idTarea, IdRutaWorkflow = identidad.IdRuta.Value, IdEstadoWorkflow = tarea.IdEstado
            };
        }
        catch (OperationCanceledException) { throw; }
        catch (FalloActualizacionTipologiaException) { throw; }
        catch (Exception causa) { throw CrearFalloConsulta(causa); }
    }

    /// <summary>Comprueba el propietario efectivo y rechaza contradicciones o acceso meramente por grupo.</summary>
    /// <param name="tarea">Único estado activo de la tarea.</param>
    /// <param name="identidad">Grupo, ruta y actividad acreditados del actor.</param>
    /// <param name="idTarea">Identidad solicitada y acreditada en inicio de tareas.</param>
    /// <exception cref="FalloActualizacionTipologiaException">Tarea incoherente, ajena o no operativa.</exception>
    private static void ComprobarPropietarioTarea(TareaWorkflowTipologiaRow tarea, IdentidadWorkflowTipologiaRow identidad, long idTarea)
    {
        if (tarea.IdEstado <= 0 || tarea.IdTarea != idTarea || tarea.IdRuta != identidad.IdRuta || tarea.IdActividad != identidad.IdActividad
            || tarea.Estado is not 0 || tarea.EstadoActividadRadicacion is not 0 || tarea.FechaFin is not null
            || string.IsNullOrWhiteSpace(tarea.TipoActividad) || tarea.IdUsuarioDirecto < 0 || tarea.IdUsuarioFlujo is null or < 0)
            throw CrearRechazo("TIPDOC-UPD-ACCESS-DENIED");
        if (tarea.IdUsuarioFlujo is > 0 && tarea.IdUsuarioDirecto is > 0 && tarea.IdUsuarioDirecto != tarea.IdUsuarioFlujo)
            throw CrearRechazo("TIPDOC-UPD-ACCESS-DENIED");
        var propietario = tarea.IdUsuarioFlujo is > 0 ? tarea.IdUsuarioFlujo : tarea.IdUsuarioDirecto;
        if (propietario != identidad.IdUsuario) throw CrearRechazo("TIPDOC-UPD-ACCESS-DENIED");
    }

    /// <summary>Exige que el claim del módulo coincida con la relación actual única del usuario de Gestión.</summary>
    /// <param name="actor">Identidad autenticada.</param>
    /// <param name="conexion">Conexión documental recibida.</param>
    /// <param name="transaccion">Transacción documental recibida.</param>
    /// <param name="cancelacion">Cancelación comprobada.</param>
    /// <returns>Tarea completada solo con una relación vigente coincidente.</returns>
    /// <exception cref="FalloActualizacionTipologiaException">Relación ausente, ambigua o contradictoria.</exception>
    private async Task ComprobarRelacionGestionAsync(ActorActualizacionTipologia actor, IDbConnection conexion, IDbTransaction transaccion, CancellationToken cancelacion)
    {
        var filas = await ConsultarContextoAsync<RelacionActorTipologiaRow>(new()
        {
            TableName = "remit_dest_interno", RawSelect = "Id_Remit_Dest_Int AS IdGestion, Relacion_Workflow AS IdWorkflow, Relacion_Id_Usuario_Radicacion AS IdRadicador",
            Filters = new() { ["Id_Remit_Dest_Int"] = actor.UsuarioGestionId }, Limit = 2
        }, conexion, transaccion, cancelacion).ConfigureAwait(false);
        if (filas.Count != 1 || filas[0].IdGestion != actor.UsuarioGestionId
            || (actor.Contexto == "WORKFLOW" ? filas[0].IdWorkflow : filas[0].IdRadicador) != actor.UsuarioModuloId)
            throw CrearRechazo("TIPDOC-UPD-ACCESS-DENIED");
    }

    /// <summary>Resuelve el trámite configurado en DAT con cardinalidad y dirección acreditadas, conservando el fallback externo existente.</summary>
    /// <param name="nombre">Nombre obtenido de la columna configurada, nunca del cuerpo HTTP.</param>
    /// <param name="conexion">Conexión documental recibida.</param>
    /// <param name="transaccion">Transacción documental recibida.</param>
    /// <param name="cancelacion">Cancelación comprobada.</param>
    /// <returns>Un trámite con dirección 1/2 acreditada.</returns>
    /// <exception cref="FalloActualizacionTipologiaException">Ausencia, multiplicidad o dirección no reconocida.</exception>
    private async Task<TramiteContextoTipologiaRow> ResolverTramiteWorkflowAsync(string nombre, IDbConnection conexion,
        IDbTransaction transaccion, CancellationToken cancelacion)
    {
        var consulta = new QueryOptions
        {
            TableName = "tipo_doc_entrante", RawSelect = "id_Tipo_Doc_Entrante AS IdTramite, tipo_tramite_entrante_saliente AS Direccion",
            Filters = new() { ["Descripcion_Doc"] = nombre.Trim() }, Limit = 2
        };
        var filas = await ConsultarContextoAsync<TramiteContextoTipologiaRow>(consulta, conexion, transaccion, cancelacion).ConfigureAwait(false);
        if (filas.Count == 0)
        {
            consulta.Filters = new() { ["nombre_tramite"] = nombre.Trim(), ["tipo_tramite"] = 2 };
            filas = await ConsultarContextoAsync<TramiteContextoTipologiaRow>(consulta, conexion, transaccion, cancelacion).ConfigureAwait(false);
        }
        if (filas.Count > 1) throw CrearRechazo("TIPDOC-UPD-CONTEXT-AMBIGUOUS");
        if (filas.Count != 1 || filas[0].IdTramite <= 0 || filas[0].Direccion is not (1 or 2))
            throw CrearRechazo("TIPDOC-UPD-CONFIGURATION-INVALID");
        return filas[0];
    }

    /// <summary>Exige motores transaccionales para no atribuir a FOR UPDATE una protección que la tabla no ofrece.</summary>
    /// <param name="tablas">Nombres fijos o configurados y validados que participan en la autorización.</param>
    /// <param name="conexion">Conexión del alias donde deben existir.</param>
    /// <param name="transaccion">Transacción recibida; los metadatos no se consultan con FOR UPDATE.</param>
    /// <param name="cancelacion">Cancelación comprobada.</param>
    /// <returns>Tarea completada solo si todas las tablas existen una vez y usan InnoDB.</returns>
    /// <exception cref="FalloActualizacionTipologiaException">Motor ausente, ambiguo o no transaccional.</exception>
    private async Task ComprobarTablasTransaccionalesAsync(IReadOnlyList<string> tablas, IDbConnection conexion,
        IDbTransaction transaccion, CancellationToken cancelacion)
    {
        var parametros = tablas.Select((tabla, indice) => new KeyValuePair<string, object>("tabla" + indice, tabla)).ToDictionary(x => x.Key, x => x.Value);
        var filas = await ConsultarContextoAsync<TablaContextoTipologiaRow>(new()
        {
            TableName = "information_schema.TABLES", RawSelect = "TABLE_NAME AS Nombre, ENGINE AS Motor",
            RawConditions = ["WHERE TABLE_SCHEMA = DATABASE() AND TABLE_NAME IN (" + string.Join(",", parametros.Keys.Select(x => "@" + x)) + ")"],
            RawParameters = parametros
        }, conexion, transaccion, cancelacion, bloquear: false).ConfigureAwait(false);
        if (filas.Count != tablas.Count || filas.Select(x => x.Nombre).Distinct(StringComparer.OrdinalIgnoreCase).Count() != tablas.Count
            || tablas.Any(tabla => !filas.Any(x => string.Equals(x.Nombre, tabla, StringComparison.OrdinalIgnoreCase)
                && string.Equals(x.Motor, "InnoDB", StringComparison.OrdinalIgnoreCase))))
            throw CrearRechazo("TIPDOC-UPD-CONFIGURATION-INVALID");
    }

    /// <summary>Valida la entrada interna y la pertenencia de la transacción antes de consultar.</summary>
    /// <param name="actor">Identidad autenticada del módulo.</param>
    /// <param name="contexto">Contexto fijo del método invocado.</param>
    /// <param name="conexion">Conexión que debe estar abierta.</param>
    /// <param name="transaccion">Transacción que debe pertenecer a esa conexión.</param>
    /// <exception cref="FalloActualizacionTipologiaException">Identidad o transacción inválidas.</exception>
    private static void ValidarActorTransaccion(ActorActualizacionTipologia actor, string contexto, IDbConnection conexion, IDbTransaction transaccion)
    {
        if (actor is null || actor.UsuarioGestionId <= 0 || actor.UsuarioModuloId <= 0 || actor.Contexto != contexto
            || string.IsNullOrWhiteSpace(actor.AliasDocumental) || conexion?.State != ConnectionState.Open || transaccion?.Connection != conexion)
            throw CrearRechazo("TIPDOC-UPD-ACCESS-DENIED");
    }

    /// <summary>Comprueba nombres obtenidos de configuración antes de usarlos como identificadores SQL.</summary>
    /// <param name="valor">Nombre de tabla/campo configurado.</param>
    /// <returns>True solo para un identificador simple no vacío.</returns>
    private static bool EsIdentificador(string? valor) => valor is not null && Identificador.IsMatch(valor);

    /// <summary>Lee filas bajo bloqueo, conservando causa y rechazando Data indeterminado.</summary>
    /// <typeparam name="TFila">Proyección de contexto consultada.</typeparam>
    /// <param name="consulta">Consulta parametrizada con identificadores fijos o verificados.</param>
    /// <param name="conexion">Conexión recibida.</param>
    /// <param name="transaccion">Transacción recibida.</param>
    /// <param name="cancelacion">Cancelación antes y después de la consulta.</param>
    /// <param name="bloquear">False solo para information_schema; los registros de autorización permanecen bloqueados.</param>
    /// <returns>Filas reales, incluida ausencia acreditada.</returns>
    /// <exception cref="FalloActualizacionTipologiaException">Consulta fallida o indeterminada.</exception>
    private async Task<IReadOnlyList<TFila>> ConsultarContextoAsync<TFila>(QueryOptions consulta, IDbConnection conexion,
        IDbTransaction transaccion, CancellationToken cancelacion, bool bloquear = true) where TFila : class
    {
        cancelacion.ThrowIfCancellationRequested();
        consulta.LockMode = bloquear ? QueryLockMode.ForUpdate : QueryLockMode.None;
        var resultado = await _motor.GetAllBeginTransAsync<TFila>(consulta, conexion, transaccion, bloquear).ConfigureAwait(false);
        cancelacion.ThrowIfCancellationRequested();
        if (!resultado.Success || resultado.Data is null)
            throw new FalloActualizacionTipologiaException("TIPDOC-UPD-RESTRICTION-CHECK-FAILED", "context", Operacion,
                resultado.Cause, resultado.ErrorMessage, resultado.Cause is MySqlException mysql ? mysql.Number.ToString(CultureInfo.InvariantCulture) : null);
        return resultado.Data.ToArray();
    }

    /// <summary>Conserva fallos inesperados de lectura sin publicarlos ni convertirlos en ausencia.</summary>
    /// <param name="causa">Excepción original del motor.</param>
    /// <returns>Fallo funcional interno con causa acreditada.</returns>
    private static FalloActualizacionTipologiaException CrearFalloConsulta(Exception causa) => new(
        "TIPDOC-UPD-RESTRICTION-CHECK-FAILED", "context", Operacion, causa,
        codigoTecnico: causa is MySqlException mysql ? mysql.Number.ToString(CultureInfo.InvariantCulture) : null);

    /// <summary>Crea rechazos de acceso/contexto con códigos controlados del contrato nuevo.</summary>
    /// <param name="codigo">Código funcional fijo.</param>
    /// <returns>Excepción interna sin datos documentales.</returns>
    private static FalloActualizacionTipologiaException CrearRechazo(string codigo) => new(codigo, "context", Operacion);
}
