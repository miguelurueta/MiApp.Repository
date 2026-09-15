using MiApp.Models.Models.GestorDocumental.ContextoDocumental;
using MiApp.Repository.DataAccess;
using System.Text.RegularExpressions;

namespace MiApp.Repository.Repositorio.GestorDocumental.ContextoDocumental;

public enum ContextoDocumentalQueryStatus { Ready, NotFound, Forbidden, Ambiguous, InvalidConfiguration, WorkflowMismatch }

public sealed record ContextoDocumentalQueryResult(
    ContextoDocumentalQueryStatus Status,
    IReadOnlyList<ContextoDocumentalCandidate> Candidates);

public interface IContextoDocumentalRepository
{
    Task<ContextoDocumentalQueryResult> ResolveRadicacionAsync(
        string radicado, string? tipo, string defaultAlias, CancellationToken cancellationToken,
        int? usuarioId = null);
    Task<ContextoDocumentalQueryResult> ResolveWorkflowAsync(
        string radicado, int idRutaWorkflow, int idTareaWorkflow, string workflowAlias,
        string documentAlias, CancellationToken cancellationToken, string? usuarioLogin = null);
    Task<bool> HasDocumentRelationFieldAsync(
        string nombreGabinete, string documentAlias, CancellationToken cancellationToken);
}

public sealed class ContextoDocumentalRepository(IDapperCrudEngine crud) : IContextoDocumentalRepository
{
    private static readonly Regex SafeIdentifier = new(
        "^[A-Za-z_][A-Za-z0-9_]*$", RegexOptions.CultureInvariant | RegexOptions.Compiled);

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
        if (!result.Success) throw new InvalidOperationException("Document context query failed.");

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
            if (!existence.Success) throw new InvalidOperationException("Document context existence query failed.");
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

    public async Task<bool> HasDocumentRelationFieldAsync(
        string nombreGabinete, string documentAlias, CancellationToken cancellationToken)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(nombreGabinete);
        ArgumentException.ThrowIfNullOrWhiteSpace(documentAlias);
        var rows = await QueryAsync<FieldRow>(new QueryOptions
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

    public async Task<ContextoDocumentalQueryResult> ResolveWorkflowAsync(
        string radicado, int idRutaWorkflow, int idTareaWorkflow, string workflowAlias,
        string documentAlias, CancellationToken cancellationToken, string? usuarioLogin = null)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(radicado);
        ArgumentException.ThrowIfNullOrWhiteSpace(workflowAlias);
        ArgumentException.ThrowIfNullOrWhiteSpace(documentAlias);
        if (idRutaWorkflow <= 0) throw new ArgumentOutOfRangeException(nameof(idRutaWorkflow));
        if (idTareaWorkflow <= 0) throw new ArgumentOutOfRangeException(nameof(idTareaWorkflow));

        var routes = await QueryAsync<RouteRow>(new QueryOptions
        {
            DefaultAlias = workflowAlias.Trim(), TableName = "rutas_workflow",
            RawSelect = "CAST(Nombre_Ruta AS CHAR) AS RouteName", Filters = new() { ["id_Ruta"] = idRutaWorkflow }, Limit = 2
        }, cancellationToken).ConfigureAwait(false);
        if (routes.Length == 0) return new(ContextoDocumentalQueryStatus.NotFound, []);
        if (routes.Length != 1 || !SafeIdentifier.IsMatch(routes[0].RouteName ?? string.Empty))
            return new(ContextoDocumentalQueryStatus.InvalidConfiguration, []);

        var tasks = await QueryAsync<TaskRow>(new QueryOptions
        {
            DefaultAlias = workflowAlias.Trim(),
            TableName = $"DAT_ADIC_TAR{routes[0].RouteName}",
            RawSelect = "RADICADO AS Radicado, ID_GABINETE AS IdGabinete",
            Filters = new() { ["INICIO_TAREAS_WORKFLOW_ID_TAREA"] = idTareaWorkflow }, Limit = 2
        }, cancellationToken).ConfigureAwait(false);
        if (tasks.Length == 0) return new(ContextoDocumentalQueryStatus.NotFound, []);
        if (tasks.Length != 1) return new(ContextoDocumentalQueryStatus.Ambiguous, []);
        if (!string.Equals(tasks[0].Radicado?.Trim(), radicado.Trim(), StringComparison.OrdinalIgnoreCase))
            return new(ContextoDocumentalQueryStatus.WorkflowMismatch, []);

        if (!string.IsNullOrWhiteSpace(usuarioLogin))
        {
            var accessRows = await QueryAsync<WorkflowAccessRow>(new QueryOptions
            {
                DefaultAlias = workflowAlias.Trim(),
                TableName = "wf_gestion_tarea_usuario g",
                RawSelect = "g.id_gestion_tarea_usuario AS Id",
                Joins = ["INNER JOIN usuario_workflow u ON u.idU_suario = g.usuario_workflow_idU_suario"],
                Filters = new()
                {
                    ["g.inicio_tareas_workflow_id_Tarea"] = idTareaWorkflow,
                    ["u.login_Usuario"] = usuarioLogin.Trim()
                },
                Limit = 1
            }, cancellationToken).ConfigureAwait(false);
            if (accessRows.Length == 0)
                return new(ContextoDocumentalQueryStatus.Forbidden, []);
        }

        var cabinets = await QueryAsync<CabinetRow>(new QueryOptions
        {
            DefaultAlias = workflowAlias.Trim(), TableName = "configuracion_gabinete",
            RawSelect = "CAST(Nombre_Gabinete AS CHAR) AS NombreGabinete",
            Filters = new() { ["id_Gabinete"] = tasks[0].IdGabinete }, Limit = 2
        }, cancellationToken).ConfigureAwait(false);
        if (cabinets.Length == 0) return new(ContextoDocumentalQueryStatus.NotFound, []);
        if (cabinets.Length != 1 || string.IsNullOrWhiteSpace(cabinets[0].NombreGabinete))
            return new(ContextoDocumentalQueryStatus.InvalidConfiguration, []);

        var hasRelationField = await HasDocumentRelationFieldAsync(cabinets[0].NombreGabinete!, documentAlias, cancellationToken)
            .ConfigureAwait(false);
        if (!hasRelationField) return new(ContextoDocumentalQueryStatus.InvalidConfiguration, []);
        var candidate = new ContextoDocumentalCandidate
        {
            Radicado = tasks[0].Radicado!.Trim(), NombreGabinete = cabinets[0].NombreGabinete!.Trim(),
            CampoRadicado = ContextoDocumentalPolicyCatalog.DocumentRelationField,
            IdTareaWorkflow = idTareaWorkflow, BusinessKey = tasks[0].Radicado!.Trim()
        };
        return new(ContextoDocumentalQueryStatus.Ready, [candidate]);
    }

    private async Task<T[]> QueryAsync<T>(QueryOptions options, CancellationToken cancellationToken) where T : class
    {
        cancellationToken.ThrowIfCancellationRequested();
        var result = await crud.GetAllAsync<T>(options).ConfigureAwait(false);
        cancellationToken.ThrowIfCancellationRequested();
        if (!result.Success) throw new InvalidOperationException("Document context persistence query failed.");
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
    private sealed class RouteRow { public string? RouteName { get; init; } }
    private sealed class TaskRow { public string? Radicado { get; init; } public int IdGabinete { get; init; } }
    private sealed class CabinetRow { public string? NombreGabinete { get; init; } }
    private sealed class WorkflowAccessRow { public long Id { get; init; } }
}
