using MiApp.Models.Models.GestorDocumental.ContextoDocumental;
using MiApp.Repository.DataAccess;
using System.Text.RegularExpressions;

namespace MiApp.Repository.Repositorio.GestorDocumental.ContextoDocumental;

public enum ContextoDocumentalQueryStatus { Ready, NotFound, Forbidden, Ambiguous, InvalidConfiguration, WorkflowMismatch }

/// <summary>Resultado interno de candidatos o rechazo, con causa opcional conservada sin alterar su constructor.</summary>
/// <param name="Status">Estado controlado de resolución.</param>
/// <param name="Candidates">Candidatos técnicos del contexto acreditado.</param>
public sealed record ContextoDocumentalQueryResult(
    ContextoDocumentalQueryStatus Status,
    IReadOnlyList<ContextoDocumentalCandidate> Candidates)
{
    /// <summary>Causa interna disponible del resolutor, excluida del contrato serializado.</summary>
    [System.Text.Json.Serialization.JsonIgnore] public Exception? Causa { get; init; }
}

public sealed record WorkflowTaskContext(
    int IdTareaWorkflow,
    string Radicado,
    int IdGabinete,
    int IdActividad,
    int? IdUsuarioWorkflow,
    DateTime? FechaSeleccion,
    DateTime? FechaFin,
    int EstadoTarea,
    int EstadoModuloRadicado,
    int EstadoActividadModuloRadicado,
    string TipoActividad);

public sealed record WorkflowTaskContextQueryResult(
    ContextoDocumentalQueryStatus Status,
    string? RouteName,
    IReadOnlyList<WorkflowTaskContext> Tasks);

public sealed class WorkflowRouteRow { public string? RouteName { get; init; } }
public sealed class WorkflowTaskRow
{
    public int IdTareaWorkflow { get; init; }
    public string? Radicado { get; init; }
    public int IdGabinete { get; init; }
    public int IdActividad { get; init; }
    public int? IdUsuarioWorkflow { get; init; }
    public DateTime? FechaSeleccion { get; init; }
    public DateTime? FechaFin { get; init; }
    public int EstadoTarea { get; init; }
    public int EstadoModuloRadicado { get; init; }
    public int EstadoActividadModuloRadicado { get; init; }
    public string? TipoActividad { get; init; }
}

public interface IContextoDocumentalRepository
{
    Task<ContextoDocumentalQueryResult> ResolveRadicacionAsync(
        string radicado, string? tipo, string defaultAlias, CancellationToken cancellationToken,
        int? usuarioId = null);
    Task<WorkflowTaskContextQueryResult> ResolveWorkflowTaskAsync(
        string radicado, int idRutaWorkflow, int idTareaWorkflow, string workflowAlias,
        CancellationToken cancellationToken);
    Task<ContextoDocumentalQueryResult> ResolveWorkflowCabinetAsync(
        WorkflowTaskContext task, string workflowAlias, string documentAlias,
        CancellationToken cancellationToken);
    Task<bool> HasDocumentRelationFieldAsync(
        string nombreGabinete, string documentAlias, CancellationToken cancellationToken);
}

public sealed class ContextoDocumentalRepository(IDapperCrudEngine crud) : IContextoDocumentalRepository
{
    private static readonly Regex SafeIdentifier = new(
        "^[A-Za-z_][A-Za-z0-9_]*$", RegexOptions.CultureInvariant | RegexOptions.Compiled);

    /// <summary>Consulta radicación por relación y radicador sin perder el fallo original del motor.</summary>
    /// <param name="radicado">Radicado a acreditar.</param>
    /// <param name="tipo">Filtro opcional entrante o saliente.</param>
    /// <param name="defaultAlias">Alias documental del servidor.</param>
    /// <param name="cancellationToken">Cancelación de admisión y retorno de lectura.</param>
    /// <param name="usuarioId">Radicador acreditado opcional.</param>
    /// <returns>Candidatos únicos o rechazo controlado; los errores de persistencia conservan causa y código.</returns>
    /// <remarks>Nombre conservado por contrato público de IContextoDocumentalRepository y sus consumidores existentes; excepción LEG-07.</remarks>
    public async Task<ContextoDocumentalQueryResult> ResolveRadicacionAsync(
        string radicado, string? tipo, string defaultAlias, CancellationToken cancellationToken,
        int? usuarioId = null)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(radicado);
        ArgumentException.ThrowIfNullOrWhiteSpace(defaultAlias);
        if (usuarioId.HasValue && usuarioId <= 0) throw new ArgumentOutOfRangeException(nameof(usuarioId));
        cancellationToken.ThrowIfCancellationRequested();

        var filters = new Dictionary<string, object>
        {
            ["r.consecutivo_radicado"] = radicado.Trim()
        };
        if (usuarioId.HasValue)
            filters["r.id_usuario_radicado"] = usuarioId.Value;
        if (!string.IsNullOrWhiteSpace(tipo))
            filters["t.tipo_tramite_entrante_saliente"] =
                string.Equals(tipo.Trim(), "entrante", StringComparison.OrdinalIgnoreCase) ? 1 : 2;

        var result = await crud.GetAllAsync<RadicacionRow>(new QueryOptions
        {
            DefaultAlias = defaultAlias.Trim(),
            TableName = "ra_rad_estados_modulo_radicacion r",
            RawSelect = "r.consecutivo_radicado AS Radicado, CASE t.tipo_tramite_entrante_saliente WHEN 1 THEN 'entrante' WHEN 2 THEN 'saliente' ELSE NULL END AS Tipo, t.nombre_gabinete_workflow AS NombreGabinete, r.id_tarea_workflow AS IdTareaWorkflow",
            Joins = ["INNER JOIN tipo_doc_entrante t ON t.id_Tipo_Doc_Entrante = r.tipo_doc_entrante_id_Tipo_Doc_Entrante"],
            Filters = filters
        }).ConfigureAwait(false);
        cancellationToken.ThrowIfCancellationRequested();
        if (!result.Success) throw new InvalidOperationException("Document context query failed.", result.Cause) { Data = { ["CodigoResultadoListado"] = result.ErrorCode } };

        var rows = result.Data?.ToArray() ?? [];
        if (rows.Length == 0)
        {
            var existence = await crud.GetAllAsync<RadicacionRow>(new QueryOptions
            {
                DefaultAlias = defaultAlias.Trim(),
                TableName = "ra_rad_estados_modulo_radicacion r",
                RawSelect = "r.consecutivo_radicado AS Radicado",
                Filters = new() { ["r.consecutivo_radicado"] = radicado.Trim() },
                Limit = 1
            }).ConfigureAwait(false);
            cancellationToken.ThrowIfCancellationRequested();
            if (!existence.Success) throw new InvalidOperationException("Document context existence query failed.", existence.Cause) { Data = { ["CodigoResultadoListado"] = existence.ErrorCode } };
            return new(existence.Data?.Any() == true
                ? ContextoDocumentalQueryStatus.Forbidden
                : ContextoDocumentalQueryStatus.NotFound, []);
        }
        var candidates = rows.Select(x => new ContextoDocumentalCandidate
        {
            Radicado = x.Radicado?.Trim() ?? string.Empty,
            Tipo = x.Tipo?.Trim().ToLowerInvariant(),
            NombreGabinete = x.NombreGabinete?.Trim() ?? string.Empty,
            IdTareaWorkflow = x.IdTareaWorkflow,
            BusinessKey = x.Radicado?.Trim() ?? string.Empty
        }).ToArray();
        var distinct = candidates.Select(x => $"{x.Radicado}|{x.Tipo}|{x.NombreGabinete}|{x.IdTareaWorkflow}")
            .Distinct(StringComparer.OrdinalIgnoreCase).Count();
        return new(distinct == 1 ? ContextoDocumentalQueryStatus.Ready : ContextoDocumentalQueryStatus.Ambiguous, candidates);
    }

    /// <summary>Comprueba el campo ENLASE en los metadatos del gabinete acreditado.</summary>
    /// <param name="nombreGabinete">Gabinete de persistencia a contrastar.</param>
    /// <param name="documentAlias">Alias documental del servidor.</param>
    /// <param name="cancellationToken">Cancelación de las lecturas.</param>
    /// <returns>True cuando existe un campo válido; rechaza configuración ambigua y conserva fallos del motor.</returns>
    /// <remarks>Nombre conservado por contrato público de IContextoDocumentalRepository y sus consumidores existentes; excepción LEG-07.</remarks>
    public async Task<bool> HasDocumentRelationFieldAsync(
        string nombreGabinete, string documentAlias, CancellationToken cancellationToken)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(nombreGabinete);
        ArgumentException.ThrowIfNullOrWhiteSpace(documentAlias);
        var rows = await ConsultarFilasContextoPersistidoAsync<FieldRow>(new QueryOptions
        {
            DefaultAlias = documentAlias.Trim(),
            TableName = "detalle_gabienete",
            RawSelect = "CAST(CAMPO AS CHAR) AS CampoRadicado",
            Filters = new()
            {
                ["GABINETE"] = nombreGabinete.Trim(),
                ["CAMPO"] = ContextoDocumentalPolicyCatalog.DocumentRelationField
            },
            Limit = 2
        }, cancellationToken).ConfigureAwait(false);
        if (rows.Length == 0) return false;
        var fields = rows.Select(x => x.CampoRadicado?.Trim()).Where(x => !string.IsNullOrWhiteSpace(x))
            .Distinct(StringComparer.OrdinalIgnoreCase).ToArray();
        if (fields.Length != 1 || !ContextoDocumentalPolicyCatalog.IsDocumentRelationField(fields[0]))
            throw new InvalidOperationException("Document field configuration is ambiguous or invalid.");
        return true;
    }

    /// <summary>Consulta ruta y estado operativo de una tarea preservando las causas de lectura.</summary>
    /// <param name="radicado">Radicado que debe corresponder a la tarea.</param>
    /// <param name="idRutaWorkflow">Ruta positiva del contexto.</param>
    /// <param name="idTareaWorkflow">Tarea positiva acreditada.</param>
    /// <param name="workflowAlias">Alias Workflow del servidor.</param>
    /// <param name="cancellationToken">Cancelación de las lecturas.</param>
    /// <returns>Estado y tarea única o rechazo; no concede asignación ni publica causas.</returns>
    /// <remarks>Nombre conservado por contrato público de IContextoDocumentalRepository y sus consumidores existentes; excepción LEG-07.</remarks>
    public async Task<WorkflowTaskContextQueryResult> ResolveWorkflowTaskAsync(
        string radicado, int idRutaWorkflow, int idTareaWorkflow, string workflowAlias,
        CancellationToken cancellationToken)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(radicado);
        ArgumentException.ThrowIfNullOrWhiteSpace(workflowAlias);
        if (idRutaWorkflow <= 0) throw new ArgumentOutOfRangeException(nameof(idRutaWorkflow));
        if (idTareaWorkflow <= 0) throw new ArgumentOutOfRangeException(nameof(idTareaWorkflow));

        var routes = await ConsultarFilasContextoPersistidoAsync<WorkflowRouteRow>(new QueryOptions
        {
            DefaultAlias = workflowAlias.Trim(), TableName = "rutas_workflow",
            RawSelect = "CAST(Nombre_Ruta AS CHAR) AS RouteName", Filters = new() { ["id_Ruta"] = idRutaWorkflow }, Limit = 2
        }, cancellationToken).ConfigureAwait(false);
        if (routes.Length == 0) return new(ContextoDocumentalQueryStatus.NotFound, null, []);
        if (routes.Length != 1 || !SafeIdentifier.IsMatch(routes[0].RouteName ?? string.Empty))
            return new(ContextoDocumentalQueryStatus.InvalidConfiguration, null, []);

        var routeName = routes[0].RouteName!.Trim();
        var tasks = await ConsultarFilasContextoPersistidoAsync<WorkflowTaskRow>(new QueryOptions
        {
            DefaultAlias = workflowAlias.Trim(),
            TableName = "estados_tarea_workflow etw",
            RawSelect = "etw.Inicio_Tareas_Workflow_id_Tarea AS IdTareaWorkflow, DAT.RADICADO AS Radicado, DAT.ID_GABINETE AS IdGabinete, etw.id_actividad AS IdActividad, etw.id_usuario AS IdUsuarioWorkflow, etw.Fecha_Seleccion AS FechaSeleccion, etw.Fecha_Fin AS FechaFin, etw.estado_tarea AS EstadoTarea, DAT.estado_modulo_radicado AS EstadoModuloRadicado, etw.ESTADO_ACTIVIDA_MODULO_RAD AS EstadoActividadModuloRadicado, agw.Tipo_Actividad AS TipoActividad",
            Joins =
            [
                $"INNER JOIN DAT_ADIC_TAR{routeName} DAT ON DAT.INICIO_TAREAS_WORKFLOW_ID_TAREA = etw.Inicio_Tareas_Workflow_id_Tarea",
                "INNER JOIN listado_actividades_workflow law ON law.Id_Actividad = etw.Id_Actividad",
                "INNER JOIN actividades_generales_workflow agw ON agw.Id_Actividad_General = law.Actividades_Generales_Workflow_Id_Actividad_General"
            ],
            Filters = new()
            {
                ["etw.Inicio_Tareas_Workflow_id_Tarea"] = idTareaWorkflow,
                ["etw.ESTADO_TAREA"] = 0,
                ["etw.ESTADO_ACTIVIDA_MODULO_RAD"] = 0
            },
            AdvancedFilters =
            [
                new AdvancedFilterCondition { Column = "etw.Fecha_Seleccion", Operators = "IS NULL", Value = 0 },
                new AdvancedFilterCondition { Column = "etw.Fecha_Fin", Operators = "IS NULL", Value = 0 }
            ]
        }, cancellationToken).ConfigureAwait(false);
        if (tasks.Length == 0) return new(ContextoDocumentalQueryStatus.NotFound, routeName, []);
        if (tasks.Length != 1) return new(ContextoDocumentalQueryStatus.Ambiguous, routeName, []);
        if (!string.Equals(tasks[0].Radicado?.Trim(), radicado.Trim(), StringComparison.OrdinalIgnoreCase))
            return new(ContextoDocumentalQueryStatus.WorkflowMismatch, routeName, []);

        var task = tasks[0];
        return new(ContextoDocumentalQueryStatus.Ready, routeName,
        [
            new WorkflowTaskContext(task.IdTareaWorkflow, task.Radicado!.Trim(), task.IdGabinete,
                task.IdActividad, task.IdUsuarioWorkflow, task.FechaSeleccion, task.FechaFin,
                task.EstadoTarea, task.EstadoModuloRadicado, task.EstadoActividadModuloRadicado,
                task.TipoActividad?.Trim() ?? string.Empty)
        ]);
    }

    /// <summary>Resuelve el gabinete configurado de la tarea y acredita su relación documental.</summary>
    /// <param name="task">Tarea ya contrastada por el resolutor.</param>
    /// <param name="workflowAlias">Alias de configuración Workflow.</param>
    /// <param name="documentAlias">Alias del gabinete documental.</param>
    /// <param name="cancellationToken">Cancelación de las lecturas.</param>
    /// <returns>Gabinete canónico o configuración inválida, conservando errores originales de consulta.</returns>
    /// <remarks>Nombre conservado por contrato público de IContextoDocumentalRepository y sus consumidores existentes; excepción LEG-07.</remarks>
    public async Task<ContextoDocumentalQueryResult> ResolveWorkflowCabinetAsync(
        WorkflowTaskContext task, string workflowAlias, string documentAlias,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(task);
        ArgumentException.ThrowIfNullOrWhiteSpace(workflowAlias);
        ArgumentException.ThrowIfNullOrWhiteSpace(documentAlias);

        var cabinets = await ConsultarFilasContextoPersistidoAsync<CabinetRow>(new QueryOptions
        {
            DefaultAlias = workflowAlias.Trim(), TableName = "configuracion_gabinete",
            RawSelect = "CAST(Nombre_Gabinete AS CHAR) AS NombreGabinete",
            Filters = new() { ["id_Gabinete"] = task.IdGabinete }, Limit = 2
        }, cancellationToken).ConfigureAwait(false);
        if (cabinets.Length == 0) return new(ContextoDocumentalQueryStatus.NotFound, []);
        if (cabinets.Length != 1 || string.IsNullOrWhiteSpace(cabinets[0].NombreGabinete))
            return new(ContextoDocumentalQueryStatus.InvalidConfiguration, []);

        var hasRelationField = await HasDocumentRelationFieldAsync(cabinets[0].NombreGabinete!, documentAlias, cancellationToken)
            .ConfigureAwait(false);
        if (!hasRelationField) return new(ContextoDocumentalQueryStatus.InvalidConfiguration, []);
        var candidate = new ContextoDocumentalCandidate
        {
            Radicado = task.Radicado, NombreGabinete = cabinets[0].NombreGabinete!.Trim(),
            CampoRadicado = ContextoDocumentalPolicyCatalog.DocumentRelationField,
            IdTareaWorkflow = task.IdTareaWorkflow, BusinessKey = task.Radicado
        };
        return new(ContextoDocumentalQueryStatus.Ready, [candidate]);
    }

    /// <summary>Consulta filas de contexto con el motor compartido y conserva fallo, causa y código sin convertirlos en vacío.</summary>
    /// <typeparam name="T">Proyección interna de lectura.</typeparam>
    /// <param name="options">Consulta parametrizada construida por el repositorio.</param>
    /// <param name="cancellationToken">Cancelación antes y después del motor legacy.</param>
    /// <returns>Filas materializadas o excepción con causa y código observados.</returns>
    private async Task<T[]> ConsultarFilasContextoPersistidoAsync<T>(QueryOptions options, CancellationToken cancellationToken) where T : class
    {
        cancellationToken.ThrowIfCancellationRequested();
        var result = await crud.GetAllAsync<T>(options).ConfigureAwait(false);
        cancellationToken.ThrowIfCancellationRequested();
        if (!result.Success) throw new InvalidOperationException("Document context persistence query failed.", result.Cause) { Data = { ["CodigoResultadoListado"] = result.ErrorCode } };
        return result.Data?.ToArray() ?? [];
    }

    private sealed class RadicacionRow
    {
        public string? Radicado { get; init; }
        public string? Tipo { get; init; }
        public string? NombreGabinete { get; init; }
        public int? IdTareaWorkflow { get; init; }
    }
    private sealed class FieldRow { public string? CampoRadicado { get; init; } }
    private sealed class CabinetRow { public string? NombreGabinete { get; init; } }
}
