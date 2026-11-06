using Dapper;
using Microsoft.Data.SqlClient;
using MiApp.Models.Models.Workflow.Terminar;
using MiApp.Repository.DataAccess;
using MySql.Data.MySqlClient;

namespace MiApp.Repository.Repositorio.Workflow.Terminar;

/// <summary>Hechos persistidos de un vínculo DA; no contiene información documental ni parámetros del cliente.</summary>
public sealed record ContextoRadicacionManual
{
    public long IdEstadoRadicado { get; set; }
    public long IdTareaWorkflow { get; set; }
    public int Estado { get; set; }
    public int IdRadicador { get; set; }
    public int IdPlantilla { get; set; }
    public int IdTipoDocumento { get; set; }
    public int IdPlantillaDelTipo { get; set; }
    public int ModuloEnvio { get; set; }
    public int RequiereRespuesta { get; set; }
    public int TipoDocumentoHabilitado { get; set; }
    public int TipoTramite { get; set; }
    public int RutaConfigurada { get; set; }
    public int IdPlantillaExistente { get; set; }
    public int IdRadicadorDelActor { get; set; }
    public int IdGestionDelRadicador { get; set; }
    public int PermisoRadicar { get; set; }
}

/// <summary>Snapshot interno que obliga a revalidar el envío inicial en la transacción que actualizará DA.</summary>
public sealed record ContextoConfiableEnvioInicialRadicacion
{
    public required ContextoRadicacionManual Vinculo { get; init; }
    public long IdEstadoWorkflowInicial { get; init; }
    public int IdUsuarioGestion { get; init; }
}

/// <summary>Lecturas acotadas y revalidación de la procedencia inicial de Radicación.</summary>
public interface IWorkflowRadicacionManualContextRepository
{
    /// <summary>Consulta únicamente el vínculo persistido DA para no exigir configuración de Radicación a tareas puras o posteriores.</summary>
    /// <param name="idTarea">Tarea Workflow autorizada.</param>
    /// <param name="aliasRadicacion">Alias DA confiable disponible en el contexto del servidor.</param>
    /// <param name="cancellationToken">Cancelación de la lectura mínima.</param>
    /// <returns>Hasta dos vínculos sin filtrar estado; no consulta identidad, plantilla ni permisos.</returns>
    Task<IReadOnlyList<ContextoRadicacionManual>> ConsultarVinculosBasicosRadicacionAsync(
        long idTarea, string aliasRadicacion, CancellationToken cancellationToken);

    /// <summary>Consulta vínculos DA de la tarea sin ocultar pendientes ni enviados y conserva la cardinalidad.</summary>
    /// <param name="idTarea">Tarea autorizada en Workflow.</param>
    /// <param name="idUsuarioGestion">Actor autenticado cuya relación de radicador se consultará.</param>
    /// <param name="aliasRadicacion">Alias DA resuelto por servidor.</param>
    /// <param name="cancellationToken">Cancelación de la lectura.</param>
    /// <returns>Hasta dos filas; cero es ausencia y dos acreditan ambigüedad.</returns>
    Task<IReadOnlyList<ContextoRadicacionManual>> ConsultarVinculosRadicacionAsync(
        long idTarea, int idUsuarioGestion, string aliasRadicacion, CancellationToken cancellationToken);

    /// <summary>Obtiene los dos primeros estados para distinguir el origen inicial de una actividad posterior.</summary>
    /// <param name="idTarea">Tarea cuyo historial se comprueba.</param>
    /// <param name="aliasWorkflow">Alias Workflow autorizado.</param>
    /// <param name="cancellationToken">Cancelación de la lectura.</param>
    /// <returns>Hasta dos identificadores de estado en orden ascendente.</returns>
    Task<IReadOnlyList<long>> ConsultarPrimerosEstadosWorkflowAsync(
        long idTarea, string aliasWorkflow, CancellationToken cancellationToken);

    /// <summary>Bloquea y contrasta el snapshot después de crear el sucesor; un cambio aborta la transacción completa.</summary>
    /// <param name="topology">Topología atómica elegible del motor.</param>
    /// <param name="contexto">Hechos autorizados durante la preparación manual.</param>
    /// <param name="scope">Conexión y transacción únicas de la terminación.</param>
    /// <param name="cancellationToken">Cancelación de la operación.</param>
    /// <returns>Tarea completada si existe el mismo contexto y exactamente origen más sucesor.</returns>
    Task RevalidarContextoInicialAsync(WorkflowAtomicTopology topology,
        ContextoConfiableEnvioInicialRadicacion contexto, WorkflowTransitionScope scope,
        CancellationToken cancellationToken);
}

/// <summary>Consulta el contexto manual con CRUD y encapsula las relecturas especiales de bloqueo por proveedor.</summary>
/// <param name="crud">Motor CRUD con propagación de causa de consulta.</param>
/// <param name="dialect">Dialectos de las tablas y bloqueos de la topología autorizada.</param>
public sealed class WorkflowRadicacionManualContextRepository(IDapperCrudEngine crud, IWorkflowDatabaseDialect dialect)
    : IWorkflowRadicacionManualContextRepository
{
    private const string Proyeccion = "e.id_estado_radicado AS IdEstadoRadicado, e.id_tarea_workflow AS IdTareaWorkflow, "
        + "e.estado AS Estado, e.id_usuario_radicado AS IdRadicador, e.system_plantilla_radicado_id_Plantilla AS IdPlantilla, "
        + "COALESCE(e.tipo_doc_entrante_id_Tipo_Doc_Entrante,0) AS IdTipoDocumento, "
        + "COALESCE(t.system_plantilla_radicado_id_plantilla,0) AS IdPlantillaDelTipo, "
        + "COALESCE(t.util_tipo_modulo_envio,0) AS ModuloEnvio, COALESCE(t.requiere_respuesta,0) AS RequiereRespuesta, "
        + "COALESCE(t.estado_tipo_documento,0) AS TipoDocumentoHabilitado, COALESCE(t.tipo_tramite,0) AS TipoTramite, COALESCE(t.id_ruta,0) AS RutaConfigurada, "
        + "COALESCE(p.id_plantilla,0) AS IdPlantillaExistente, COALESCE(a.Relacion_Id_Usuario_Radicacion,0) AS IdRadicadorDelActor, "
        + "COALESCE(r.Relacion_Gestion,0) AS IdGestionDelRadicador, COALESCE(pp.Permiso_Radicado,0) AS PermisoRadicar";

    /// <summary>Lee la relación DA de la tarea sin depender de tablas de configuración, preservando ausencia y ambigüedad reales.</summary>
    /// <param name="idTarea">Tarea cuya relación se clasifica antes de consultar autorización DA.</param>
    /// <param name="aliasRadicacion">Alias DA resuelto por el servidor.</param>
    /// <param name="cancellationToken">Cancelación de la lectura.</param>
    /// <returns>Hasta dos vínculos con ID y estado; un fallo de consulta se propaga y nunca se interpreta como ausencia.</returns>
    public async Task<IReadOnlyList<ContextoRadicacionManual>> ConsultarVinculosBasicosRadicacionAsync(
        long idTarea, string aliasRadicacion, CancellationToken cancellationToken)
    {
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(idTarea);
        ArgumentException.ThrowIfNullOrWhiteSpace(aliasRadicacion);
        cancellationToken.ThrowIfCancellationRequested();
        var opciones = new QueryOptions
        {
            DefaultAlias = aliasRadicacion,
            TableName = dialect.RadicacionAliasLocalCrudTable("ra_rad_estados_modulo_radicacion"),
            RawSelect = "id_estado_radicado AS IdEstadoRadicado, id_tarea_workflow AS IdTareaWorkflow, estado AS Estado",
            Filters = new() { ["id_tarea_workflow"] = idTarea },
            Limit = 2
        };
        return await ConsultarContextoConDiagnosticoAsync<ContextoRadicacionManual>(opciones, cancellationToken).ConfigureAwait(false);
    }

    /// <summary>Consulta como máximo dos vínculos DA sin filtrar el estado, conservando evidencia de configuración incompleta.</summary>
    /// <param name="idTarea">Tarea Workflow autorizada que vincula los estados DA.</param>
    /// <param name="idUsuarioGestion">Actor autenticado cuya relación de radicador se verifica.</param>
    /// <param name="aliasRadicacion">Alias DA confiable del servidor.</param>
    /// <param name="cancellationToken">Cancelación de la consulta.</param>
    /// <returns>Filas de contexto o ausencia real; un fallo CRUD se propaga como causa técnica.</returns>
    public async Task<IReadOnlyList<ContextoRadicacionManual>> ConsultarVinculosRadicacionAsync(
        long idTarea, int idUsuarioGestion, string aliasRadicacion, CancellationToken cancellationToken)
    {
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(idTarea);
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(idUsuarioGestion);
        ArgumentException.ThrowIfNullOrWhiteSpace(aliasRadicacion);
        cancellationToken.ThrowIfCancellationRequested();
        var opciones = new QueryOptions
        {
            DefaultAlias = aliasRadicacion,
            TableName = dialect.RadicacionAliasLocalCrudTable("ra_rad_estados_modulo_radicacion") + " e",
            RawSelect = Proyeccion,
            Joins = ConstruirRelacionesContexto(dialect.RadicacionAliasLocalCrudTable),
            RawConditions = ["WHERE e.id_tarea_workflow = @IdTarea"],
            RawParameters = new() { ["IdTarea"] = idTarea, ["IdUsuarioGestion"] = idUsuarioGestion },
            Limit = 2
        };
        return await ConsultarContextoConDiagnosticoAsync<ContextoRadicacionManual>(opciones, cancellationToken).ConfigureAwait(false);
    }

    /// <summary>Consulta los dos primeros estados históricos para acreditar si el actual es el único estado de origen.</summary>
    /// <param name="idTarea">Tarea cuyo historial completo se contrasta sin filtros de selección.</param>
    /// <param name="aliasWorkflow">Alias Workflow autorizado.</param>
    /// <param name="cancellationToken">Cancelación de la consulta.</param>
    /// <returns>Hasta dos IDs en orden ascendente o excepción de persistencia con causa conservada.</returns>
    public async Task<IReadOnlyList<long>> ConsultarPrimerosEstadosWorkflowAsync(
        long idTarea, string aliasWorkflow, CancellationToken cancellationToken)
    {
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(idTarea);
        ArgumentException.ThrowIfNullOrWhiteSpace(aliasWorkflow);
        cancellationToken.ThrowIfCancellationRequested();
        var estados = await ConsultarContextoConDiagnosticoAsync<IdentificadorEstadoWorkflow>(new QueryOptions
        {
            DefaultAlias = aliasWorkflow,
            TableName = dialect.WorkflowCrudTable("estados_tarea_workflow"),
            RawSelect = "id_Estado AS IdEstado",
            Filters = new() { ["Inicio_Tareas_Workflow_id_Tarea"] = idTarea },
            OrderByFields = [new() { Column = "id_Estado", Direction = "ASC" }],
            Limit = 2
        }, cancellationToken).ConfigureAwait(false);
        return estados.Select(estado => estado.IdEstado).ToArray();
    }

    /// <summary>Ejecuta lecturas de contexto conservando operación y causa tanto en resultados fallidos como en excepciones del motor.</summary>
    /// <typeparam name="T">Proyección interna de vínculo, autorización o historial.</typeparam>
    /// <param name="opciones">Consulta construida internamente con alias y parámetros autorizados.</param>
    /// <param name="cancellationToken">Cancelación que se propaga sin transformarla en fallo de persistencia.</param>
    /// <returns>Filas leídas o excepción de lectura DA con cadena interna conservada y sin texto de proveedor publicado.</returns>
    private async Task<IReadOnlyList<T>> ConsultarContextoConDiagnosticoAsync<T>(QueryOptions opciones,
        CancellationToken cancellationToken) where T : class
    {
        try
        {
            cancellationToken.ThrowIfCancellationRequested();
            var resultado = await crud.GetAllAsync<T>(opciones).ConfigureAwait(false);
            cancellationToken.ThrowIfCancellationRequested();
            if (!resultado.Success) throw WorkflowPersistenceFailure.From(resultado, WorkflowFailureOperation.ReadRadicacion);
            return resultado.Data.ToArray();
        }
        catch (OperationCanceledException) { throw; }
        catch (WorkflowPersistenceFailureException) { throw; }
        catch (Exception excepcion)
        { throw new WorkflowPersistenceFailureException(WorkflowFailureOperation.ReadRadicacion, excepcion); }
    }

    /// <summary>Bloquea rango y contexto DA y contrasta el snapshot autorizado dentro de la transacción del envío.</summary>
    /// <param name="topology">Topología de una conexión y esquemas verificados por el gate.</param>
    /// <param name="contexto">Hechos tipados acreditados en la preparación inicial.</param>
    /// <param name="scope">Conexión/transacción comunes, con aislamiento que impide vínculos fantasma.</param>
    /// <param name="cancellationToken">Cancelación de las relecturas bloqueadas.</param>
    /// <returns>Tarea completada si no cambió el contexto; de lo contrario propaga conflicto para rollback.</returns>
    public async Task RevalidarContextoInicialAsync(WorkflowAtomicTopology topology,
        ContextoConfiableEnvioInicialRadicacion contexto, WorkflowTransitionScope scope,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(contexto);
        var esquema = topology.RadicacionSchema ?? throw new InvalidOperationException("Trusted DA schema required.");
        var sqlServer = dialect.EngineName == "sqlserver";
        if (!sqlServer && dialect.EngineName != "mysql")
            throw new WorkflowPersistenceFailureException(WorkflowFailureOperation.UpdateRadicacion,
                failureCause: WorkflowFailureCause.PersistenceContract);
        if (!sqlServer && scope.Transaction.IsolationLevel is not (System.Data.IsolationLevel.Serializable or System.Data.IsolationLevel.RepeatableRead))
            throw new WorkflowPersistenceFailureException(WorkflowFailureOperation.UpdateRadicacion,
                failureCause: WorkflowFailureCause.PersistenceContract);
        string Tabla(string nombre) => dialect.QuoteQualifiedName(esquema, nombre);
        string ConBloqueo(string nombre, string alias) => Tabla(nombre) + " " + alias
            + (sqlServer ? " WITH (UPDLOCK,HOLDLOCK,ROWLOCK)" : string.Empty);
        try
        {
            // El snapshot se relee dentro de la transacción. No se abre una segunda conexión DA.
            var relaciones = ConstruirRelacionesContexto(Tabla, sqlServer);
            var consulta = $"SELECT {(sqlServer ? "TOP (2) " : string.Empty)}{Proyeccion} FROM {ConBloqueo("ra_rad_estados_modulo_radicacion", "e")} "
                + string.Join(" ", relaciones) + " WHERE e.id_tarea_workflow = @IdTarea"
                + (sqlServer ? ";" : " LIMIT 2 FOR UPDATE;");
            var filas = (await scope.Connection.QueryAsync<ContextoRadicacionManual>(new CommandDefinition(
                consulta, new { IdTarea = contexto.Vinculo.IdTareaWorkflow, contexto.IdUsuarioGestion },
                scope.Transaction, cancellationToken: cancellationToken)).ConfigureAwait(false)).Take(2).ToArray();
            if (filas.Length != 1 || filas[0] != contexto.Vinculo)
                throw CrearConflictoContextoInicial();

            var tablaEstados = dialect.QuoteQualifiedName(topology.WorkflowSchema, "estados_tarea_workflow");
            var consultaEstados = $"SELECT {(sqlServer ? "TOP (3) " : string.Empty)}id_Estado FROM {tablaEstados}"
                + (sqlServer ? " WITH (UPDLOCK,HOLDLOCK,ROWLOCK)" : string.Empty)
                + " WHERE Inicio_Tareas_Workflow_id_Tarea = @IdTarea ORDER BY id_Estado"
                + (sqlServer ? ";" : " LIMIT 3 FOR UPDATE;");
            var estados = (await scope.Connection.QueryAsync<long>(new CommandDefinition(consultaEstados,
                new { IdTarea = contexto.Vinculo.IdTareaWorkflow }, scope.Transaction,
                cancellationToken: cancellationToken)).ConfigureAwait(false)).ToArray();
            // El motor ya creó exactamente un sucesor/final antes de actualizar DA.
            if (estados.Length != 2 || estados[0] != contexto.IdEstadoWorkflowInicial)
                throw CrearConflictoContextoInicial();
        }
        catch (OperationCanceledException) { throw; }
        catch (WorkflowTransitionConcurrencyException) { throw; }
        catch (WorkflowPersistenceFailureException) { throw; }
        catch (MySqlException excepcion) when (excepcion.Number is 1205 or 1213)
        {
            throw new WorkflowTransitionConcurrencyException(new WorkflowPersistenceFailureException(
                WorkflowFailureOperation.UpdateRadicacion, excepcion, WorkflowFailureCause.Concurrency));
        }
        catch (SqlException excepcion) when (excepcion.Number is 1205 or 1222)
        {
            throw new WorkflowTransitionConcurrencyException(new WorkflowPersistenceFailureException(
                WorkflowFailureOperation.UpdateRadicacion, excepcion, WorkflowFailureCause.Concurrency));
        }
        catch (Exception excepcion)
        { throw new WorkflowPersistenceFailureException(WorkflowFailureOperation.UpdateRadicacion, excepcion); }
    }

    /// <summary>Conserva la causa DA al señalar concurrencia al motor transaccional común.</summary>
    /// <returns>Conflicto con motivo técnico controlado y cadena interna conservada.</returns>
    private static WorkflowTransitionConcurrencyException CrearConflictoContextoInicial() =>
        new(new WorkflowPersistenceFailureException(WorkflowFailureOperation.UpdateRadicacion,
            failureCause: WorkflowFailureCause.RadicacionContextChanged));

    /// <summary>Construye relaciones estáticas; LEFT JOIN permite diagnosticar vínculos incompletos sin esconderlos.</summary>
    /// <param name="tabla">Calificador confiable de tablas según alias o esquema.</param>
    /// <param name="bloquearSqlServer">Agrega bloqueos transaccionales a cada tabla en SQL Server.</param>
    /// <returns>Relaciones parametrizadas de plantilla, tipo, actor, radicador y permiso.</returns>
    private static List<string> ConstruirRelacionesContexto(Func<string, string> tabla, bool bloquearSqlServer = false)
    {
        string Fuente(string nombre, string alias) => tabla(nombre) + " " + alias
            + (bloquearSqlServer ? " WITH (UPDLOCK,HOLDLOCK,ROWLOCK)" : string.Empty);
        return
        [
            $"LEFT JOIN {Fuente("tipo_doc_entrante", "t")} ON t.id_Tipo_Doc_Entrante = e.tipo_doc_entrante_id_Tipo_Doc_Entrante",
            $"LEFT JOIN {Fuente("system_plantilla_radicado", "p")} ON p.id_plantilla = e.system_plantilla_radicado_id_Plantilla",
            $"LEFT JOIN {Fuente("remit_dest_interno", "a")} ON a.id_Remit_Dest_Int = @IdUsuarioGestion",
            $"LEFT JOIN {Fuente("usuario_radicador", "r")} ON r.id_usuario = e.id_usuario_radicado",
            $"LEFT JOIN {Fuente("permisos_plantilla", "pp")} ON pp.Usuario_Radicador_id_usuario = e.id_usuario_radicado AND pp.System_Plantilla_Radicado_id_Plantilla = e.system_plantilla_radicado_id_Plantilla"
        ];
    }

    /// <summary>Proyección mínima de historial usada únicamente para acreditar la procedencia.</summary>
    public sealed class IdentificadorEstadoWorkflow
    {
        public long IdEstado { get; set; }
    }
}
