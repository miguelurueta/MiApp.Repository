using MiApp.Models.Models.Workflow.Terminar;
using System.Globalization;
using System.Text.RegularExpressions;
using MiApp.Repository.DataAccess;

namespace MiApp.Repository.Repositorio.Workflow.Terminar;

public enum WorkflowVirtualDestinationKind
{
    ResponsibleUser = 1,
    FilingResponsibleUser = 2
}

public enum WorkflowVirtualDestinationStatus
{
    Ready = 0,
    Missing = 1,
    Ambiguous = 2,
    InvalidConfiguration = 3
}

public sealed record WorkflowVirtualDestinationResult(
    WorkflowVirtualDestinationStatus Status,
    int WorkflowUserId,
    int WorkflowGroupId,
    int ActivityId)
{
    public bool IsReady => Status == WorkflowVirtualDestinationStatus.Ready;
}

public sealed record WorkflowVirtualRouteConfiguration(string RouteName, string RadicadoField);
public sealed record WorkflowVirtualRadicadoRow(string Radicado);
public sealed record WorkflowVirtualRadicacionRegistryRow(string TemplateName);
public sealed class WorkflowVirtualManagementUserRow
{
    public WorkflowVirtualManagementUserRow() { }
    public WorkflowVirtualManagementUserRow(object? managementUserId) => ManagementUserId = managementUserId;
    public object? ManagementUserId { get; set; }
}

public sealed class WorkflowVirtualFilingUserRow
{
    public WorkflowVirtualFilingUserRow() { }
    public WorkflowVirtualFilingUserRow(object? filingUserId) => FilingUserId = filingUserId;
    public object? FilingUserId { get; set; }
}

public sealed class WorkflowVirtualUserRelationRow
{
    public WorkflowVirtualUserRelationRow() { }
    public WorkflowVirtualUserRelationRow(object? workflowUserId) => WorkflowUserId = workflowUserId;
    public object? WorkflowUserId { get; set; }
}

public sealed class WorkflowVirtualUserGroupRow
{
    public WorkflowVirtualUserGroupRow() { }
    public WorkflowVirtualUserGroupRow(object? workflowGroupId) => WorkflowGroupId = workflowGroupId;
    public object? WorkflowGroupId { get; set; }
}

public sealed class WorkflowVirtualGroupActivityRow
{
    public WorkflowVirtualGroupActivityRow() { }
    public WorkflowVirtualGroupActivityRow(object? activityId) => ActivityId = activityId;
    public object? ActivityId { get; set; }
}

public interface IWorkflowVirtualDestinationRepository
{
    Task<WorkflowVirtualDestinationResult> ResolveAsync(
        WorkflowVirtualDestinationKind kind,
        long taskId,
        int routeId,
        string workflowAlias,
        string radicacionAlias,
        CancellationToken cancellationToken);
}

/// <summary>
/// Resolves the two legacy-compatible virtual destinations exclusively from
/// trusted Workflow/Radicacion persistence. Every hop requires exactly one row.
/// </summary>
public sealed class WorkflowVirtualDestinationRepository(
    IDapperCrudEngine crud,
    IWorkflowDatabaseDialect dialect) : IWorkflowVirtualDestinationRepository
{
    private static readonly Regex Identifier = new(
        "^[A-Za-z_][A-Za-z0-9_]*$",
        RegexOptions.CultureInvariant | RegexOptions.Compiled);

    public async Task<WorkflowVirtualDestinationResult> ResolveAsync(
        WorkflowVirtualDestinationKind kind,
        long taskId,
        int routeId,
        string workflowAlias,
        string radicacionAlias,
        CancellationToken cancellationToken)
    {
        if (taskId <= 0) throw new ArgumentOutOfRangeException(nameof(taskId));
        if (routeId <= 0) throw new ArgumentOutOfRangeException(nameof(routeId));
        ArgumentException.ThrowIfNullOrWhiteSpace(workflowAlias);
        ArgumentException.ThrowIfNullOrWhiteSpace(radicacionAlias);

        var route = await OneAsync<WorkflowVirtualRouteConfiguration>(new QueryOptions
        {
            DefaultAlias = workflowAlias,
            TableName = $"{dialect.WorkflowCrudTable("rutas_workflow")} rw",
            RawSelect = "rw.NOMBRE_RUTA AS RouteName, clr.Nombre_Campo AS RadicadoField",
            Joins =
            [
                $"INNER JOIN {dialect.WorkflowCrudTable("configuracion_listado_ruta")} clr ON clr.Rutas_Workflow_id_Ruta = rw.ID_RUTA AND clr.campo_radicado = 1"
            ],
            Filters = new() { ["ID_RUTA"] = routeId },
            Limit = 2
        }, cancellationToken).ConfigureAwait(false);
        if (!route.IsReady) return route.ToDestination();
        if (!Valid(route.Value!.RouteName) || !Valid(route.Value.RadicadoField)) return Invalid();

        var radicado = await OneAsync<WorkflowVirtualRadicadoRow>(new QueryOptions
        {
            DefaultAlias = workflowAlias,
            TableName = dialect.WorkflowCrudTable($"DAT_ADIC_TAR{route.Value.RouteName}"),
            RawSelect = $"{route.Value.RadicadoField} AS Radicado",
            Filters = new() { ["INICIO_TAREAS_WORKFLOW_ID_TAREA"] = taskId },
            Limit = 2
        }, cancellationToken).ConfigureAwait(false);
        if (!radicado.IsReady) return radicado.ToDestination();
        if (string.IsNullOrWhiteSpace(radicado.Value!.Radicado)) return Missing();

        var registry = await OneAsync<WorkflowVirtualRadicacionRegistryRow>(RadicacionOptions(
            radicacionAlias,
            "ra_registro_general_radicacion",
            "Nombre_plantilla_radicado AS TemplateName",
            "Consecutivo_Rad",
            radicado.Value.Radicado), cancellationToken).ConfigureAwait(false);
        if (!registry.IsReady) return registry.ToDestination();
        if (!Valid(registry.Value!.TemplateName)) return Invalid();

        int managementUserId;
        if (kind == WorkflowVirtualDestinationKind.ResponsibleUser)
        {
            var responsible = await OneAsync<WorkflowVirtualManagementUserRow>(RadicacionOptions(
                radicacionAlias,
                registry.Value.TemplateName,
                // Production templates preserve the historical physical mapping:
                // the internal responsible is stored in Destinatario_Externo_id_Dest_Ext.
                "Destinatario_Externo_id_Dest_Ext AS ManagementUserId",
                "Consecutivo_Rad",
                radicado.Value.Radicado), cancellationToken).ConfigureAwait(false);
            if (!responsible.IsReady) return responsible.ToDestination();
            managementUserId = ToInt32(responsible.Value!.ManagementUserId);
        }
        else
        {
            var filing = await OneAsync<WorkflowVirtualFilingUserRow>(RadicacionOptions(
                radicacionAlias,
                registry.Value.TemplateName,
                "Usuario_Radicador_id_usuario AS FilingUserId",
                "Consecutivo_Rad",
                radicado.Value.Radicado), cancellationToken).ConfigureAwait(false);
            if (!filing.IsReady) return filing.ToDestination();

            var relation = await OneAsync<WorkflowVirtualManagementUserRow>(RadicacionOptions(
                radicacionAlias,
                "usuario_radicador",
                "Relacion_Gestion AS ManagementUserId",
                "id_usuario",
                ToInt32(filing.Value!.FilingUserId)), cancellationToken).ConfigureAwait(false);
            if (!relation.IsReady) return relation.ToDestination();
            managementUserId = ToInt32(relation.Value!.ManagementUserId);
        }

        if (managementUserId <= 0) return Missing();
        var workflowUser = await OneAsync<WorkflowVirtualUserRelationRow>(RadicacionOptions(
            radicacionAlias,
            "remit_dest_interno",
            "Relacion_Workflow AS WorkflowUserId",
            "id_Remit_Dest_Int",
            managementUserId), cancellationToken).ConfigureAwait(false);
        if (!workflowUser.IsReady) return workflowUser.ToDestination();
        var workflowUserId = ToInt32(workflowUser.Value!.WorkflowUserId);
        if (workflowUserId <= 0) return Missing();

        var userGroup = await OneAsync<WorkflowVirtualUserGroupRow>(new QueryOptions
        {
            DefaultAlias = workflowAlias,
            TableName = dialect.WorkflowCrudTable("usuario_workflow"),
            RawSelect = "Grupos_Workflow_Id_Grupo AS WorkflowGroupId",
            Filters = new() { ["idU_suario"] = workflowUserId },
            Limit = 2
        }, cancellationToken).ConfigureAwait(false);
        if (!userGroup.IsReady) return userGroup.ToDestination();
        var workflowGroupId = ToInt32(userGroup.Value!.WorkflowGroupId);
        if (workflowGroupId <= 0) return Missing();

        var group = await OneAsync<WorkflowVirtualGroupActivityRow>(new QueryOptions
        {
            DefaultAlias = workflowAlias,
            TableName = dialect.WorkflowCrudTable("grupos_workflow"),
            RawSelect = "ID_ACTIVIDAD AS ActivityId",
            Filters = new()
            {
                ["ID_GRUPO"] = workflowGroupId,
                ["Rutas_Workflow_id_Ruta"] = routeId
            },
            Limit = 2
        }, cancellationToken).ConfigureAwait(false);
        if (!group.IsReady) return group.ToDestination();
        var activityId = ToInt32(group.Value!.ActivityId);
        if (activityId <= 0) return Missing();

        return new(WorkflowVirtualDestinationStatus.Ready, workflowUserId,
            workflowGroupId, activityId);
    }

    private QueryOptions RadicacionOptions(
        string alias, string table, string select, string filter, object value) => new()
    {
        DefaultAlias = alias,
        TableName = dialect.RadicacionAliasLocalCrudTable(table),
        RawSelect = select,
        Filters = new() { [filter] = value },
        Limit = 2
    };

    private async Task<OneResult<T>> OneAsync<T>(QueryOptions options, CancellationToken cancellationToken)
        where T : class
    {
        cancellationToken.ThrowIfCancellationRequested();
        var result = await crud.GetAllAsync<T>(options).ConfigureAwait(false);
        cancellationToken.ThrowIfCancellationRequested();
        if (!result.Success)
        {
            throw WorkflowPersistenceFailure.From(result, WorkflowFailureOperation.ReadDestination);
        }
        var rows = result.Data?.Take(2).ToArray() ?? [];
        return rows.Length switch
        {
            0 => new(WorkflowVirtualDestinationStatus.Missing, null),
            1 => new(WorkflowVirtualDestinationStatus.Ready, rows[0]),
            _ => new(WorkflowVirtualDestinationStatus.Ambiguous, null)
        };
    }

    private static int ToInt32(object? value)
    {
        if (value is null || value is DBNull) return 0;
        try
        {
            var number = Convert.ToInt64(value, CultureInfo.InvariantCulture);
            return number > 0 && number <= int.MaxValue ? (int)number : 0;
        }
        catch (Exception)
        {
            return 0;
        }
    }

    private static bool Valid(string? value) =>
        !string.IsNullOrWhiteSpace(value) && Identifier.IsMatch(value);

    private static WorkflowVirtualDestinationResult Missing() =>
        new(WorkflowVirtualDestinationStatus.Missing, 0, 0, 0);

    private static WorkflowVirtualDestinationResult Invalid() =>
        new(WorkflowVirtualDestinationStatus.InvalidConfiguration, 0, 0, 0);

    private sealed record OneResult<T>(WorkflowVirtualDestinationStatus Status, T? Value) where T : class
    {
        public bool IsReady => Status == WorkflowVirtualDestinationStatus.Ready;
        public WorkflowVirtualDestinationResult ToDestination() => new(Status, 0, 0, 0);
    }

}
