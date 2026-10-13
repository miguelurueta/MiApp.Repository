using System.Globalization;
using System.Text.RegularExpressions;
using MiApp.Repository.DataAccess;

namespace MiApp.Repository.Repositorio.Workflow.Terminar;

public enum WorkflowManagedRepositoryStatus
{
    Ready = 0,
    Missing = 1,
    Ambiguous = 2,
    InvalidConfiguration = 3
}

public sealed record WorkflowManagedRadicacionRow(
    long RadicacionStateId,
    long WorkflowTaskId,
    int State,
    int TemplateId,
    string TemplateName,
    string Radicado);

public sealed record WorkflowManagedResponseRow(
    long ResponseId,
    string Radicado,
    long WorkflowTaskId,
    DateTime? ResponseDate,
    string? ResponseRadicado,
    long? ResponseDocumentId,
    string? ResponseCabinet,
    string? DeliveryMethod,
    string? ShippingCompany,
    string? ShippingGuide,
    DateTime? ShippingDate,
    int? ResponseState,
    int? ApprovalState,
    DateTime? ApprovalDate,
    int? ApprovalRequestId,
    int ResponseDocumentTypeId);

public sealed record WorkflowManagedDestinationRow(
    int InternalResponsibleId,
    int WorkflowUserId,
    int WorkflowGroupId,
    int ActivityId,
    string WorkflowUserName,
    string ActivityName);

public sealed record WorkflowManagedPendingApprovalRow(long ApprovalRequestId);

public sealed record WorkflowManagedRepositoryResult<T>(
    WorkflowManagedRepositoryStatus Status,
    T? Value) where T : class
{
    public bool IsReady => Status == WorkflowManagedRepositoryStatus.Ready && Value is not null;
}

public interface IWorkflowManagedDestinationRepository
{
    Task<WorkflowManagedRepositoryResult<WorkflowManagedRadicacionRow>> ResolveRadicacionAsync(
        long radicacionStateId, long workflowTaskId, int templateId,
        string radicacionAlias, CancellationToken cancellationToken);

    Task<WorkflowManagedRepositoryResult<WorkflowManagedResponseRow>> ResolveResponseAsync(
        long workflowTaskId, string radicado, string radicacionAlias,
        CancellationToken cancellationToken);

    Task<bool> HasPendingApprovalAsync(
        long responseId, string radicacionAlias, CancellationToken cancellationToken);

    Task<WorkflowManagedRepositoryResult<WorkflowManagedDestinationRow>> ResolveDestinationAsync(
        string templateName, string radicado, int routeId,
        string radicacionAlias, string workflowAlias,
        CancellationToken cancellationToken);
}

/// <summary>
/// Performs the trusted persistence hops for managed completion. Dynamic
/// identifiers come only from the persisted template catalog and are checked
/// against a strict identifier allowlist before use.
/// </summary>
public sealed class WorkflowManagedDestinationRepository(
    IDapperCrudEngine crud,
    IWorkflowDatabaseDialect dialect) : IWorkflowManagedDestinationRepository
{
    private static readonly Regex Identifier = new(
        "^[A-Za-z_][A-Za-z0-9_]*$",
        RegexOptions.CultureInvariant | RegexOptions.Compiled);

    public Task<WorkflowManagedRepositoryResult<WorkflowManagedRadicacionRow>> ResolveRadicacionAsync(
        long radicacionStateId, long workflowTaskId, int templateId,
        string radicacionAlias, CancellationToken cancellationToken)
    {
        if (radicacionStateId <= 0) throw new ArgumentOutOfRangeException(nameof(radicacionStateId));
        if (workflowTaskId <= 0) throw new ArgumentOutOfRangeException(nameof(workflowTaskId));
        if (templateId <= 0) throw new ArgumentOutOfRangeException(nameof(templateId));
        ArgumentException.ThrowIfNullOrWhiteSpace(radicacionAlias);

        return OneAsync<WorkflowManagedRadicacionRow>(new QueryOptions
        {
            DefaultAlias = radicacionAlias,
            TableName = dialect.RadicacionAliasLocalCrudTable("ra_rad_estados_modulo_radicacion") + " estado",
            RawSelect = "estado.id_estado_radicado AS RadicacionStateId, estado.id_tarea_workflow AS WorkflowTaskId, estado.estado AS State, estado.system_plantilla_radicado_id_Plantilla AS TemplateId, plantilla.Nombre_Plantilla_Radicado AS TemplateName, estado.consecutivo_radicado AS Radicado",
            Joins =
            [
                $"INNER JOIN {dialect.RadicacionAliasLocalCrudTable("system_plantilla_radicado")} plantilla ON plantilla.id_Plantilla = estado.system_plantilla_radicado_id_Plantilla"
            ],
            Filters = new()
            {
                ["estado.id_estado_radicado"] = radicacionStateId,
                ["estado.id_tarea_workflow"] = workflowTaskId,
                ["estado.system_plantilla_radicado_id_Plantilla"] = templateId,
                ["estado.estado"] = 0
            },
            Limit = 2
        }, cancellationToken);
    }

    public Task<WorkflowManagedRepositoryResult<WorkflowManagedResponseRow>> ResolveResponseAsync(
        long workflowTaskId, string radicado, string radicacionAlias,
        CancellationToken cancellationToken)
    {
        if (workflowTaskId <= 0) throw new ArgumentOutOfRangeException(nameof(workflowTaskId));
        ArgumentException.ThrowIfNullOrWhiteSpace(radicado);
        ArgumentException.ThrowIfNullOrWhiteSpace(radicacionAlias);

        return OneAsync<WorkflowManagedResponseRow>(new QueryOptions
        {
            DefaultAlias = radicacionAlias,
            TableName = dialect.RadicacionAliasLocalCrudTable("ra_respuesta_radicado"),
            RawSelect = "ID_RESPUESTA_RADICADO AS ResponseId, RADICADO AS Radicado, ID_TAREA_WF AS WorkflowTaskId, FECHA_RESPUETA AS ResponseDate, RADICADO_RESPUESTA AS ResponseRadicado, ID_IMAGEN_RESPUESTA AS ResponseDocumentId, GABINETE_RESPUESTA AS ResponseCabinet, MEDIO_ENVIO AS DeliveryMethod, EMPRESA_ENVIO AS ShippingCompany, GUIA_ENVIO AS ShippingGuide, FECHA_ENVIO AS ShippingDate, ESTADO_RESPUESTA AS ResponseState, ESTADO_APROBACION AS ApprovalState, FECHA_REGISTRO_APROBACION AS ApprovalDate, ID_SOLICITUDES_APROBACION_RESP AS ApprovalRequestId, ID_TIPO_DOC_RESPUESTA AS ResponseDocumentTypeId",
            Filters = new()
            {
                ["ID_TAREA_WF"] = workflowTaskId,
                ["RADICADO"] = radicado
            },
            Limit = 2
        }, cancellationToken);
    }

    public async Task<bool> HasPendingApprovalAsync(
        long responseId, string radicacionAlias, CancellationToken cancellationToken)
    {
        if (responseId <= 0) throw new ArgumentOutOfRangeException(nameof(responseId));
        ArgumentException.ThrowIfNullOrWhiteSpace(radicacionAlias);
        cancellationToken.ThrowIfCancellationRequested();

        var result = await crud.GetAllAsync<WorkflowManagedPendingApprovalRow>(new QueryOptions
        {
            DefaultAlias = radicacionAlias,
            TableName = dialect.RadicacionAliasLocalCrudTable("ra_cd_solicitudes_aprobacion"),
            RawSelect = "ID_SOLICITUDES_APROBACION AS ApprovalRequestId",
            Filters = new()
            {
                ["Ra_Respuesta_Radicado_ID_RESPUESTA_RADICADO"] = responseId
            },
            RawConditions = ["AND FECHA_REGISTRO_APROBACION IS NULL"],
            Limit = 1
        }).ConfigureAwait(false);
        cancellationToken.ThrowIfCancellationRequested();
        EnsureSuccess(result.Success, result.Message);
        return result.Data?.Any() == true;
    }

    public async Task<WorkflowManagedRepositoryResult<WorkflowManagedDestinationRow>> ResolveDestinationAsync(
        string templateName, string radicado, int routeId,
        string radicacionAlias, string workflowAlias,
        CancellationToken cancellationToken)
    {
        if (!IsIdentifier(templateName)) return Invalid<WorkflowManagedDestinationRow>();
        ArgumentException.ThrowIfNullOrWhiteSpace(radicado);
        if (routeId <= 0) throw new ArgumentOutOfRangeException(nameof(routeId));
        ArgumentException.ThrowIfNullOrWhiteSpace(radicacionAlias);
        ArgumentException.ThrowIfNullOrWhiteSpace(workflowAlias);

        var responsible = await OneAsync<ResponsibleRow>(new QueryOptions
        {
            DefaultAlias = radicacionAlias,
            TableName = dialect.RadicacionAliasLocalCrudTable(templateName),
            RawSelect = "Remit_Dest_Interno_id_Remit_Dest_Int AS InternalResponsibleId",
            Filters = new() { ["Consecutivo_Rad"] = radicado },
            Limit = 2
        }, cancellationToken).ConfigureAwait(false);
        if (!responsible.IsReady) return ConvertResult<ResponsibleRow, WorkflowManagedDestinationRow>(responsible);
        var internalResponsibleId = ToPositiveInt(responsible.Value!.InternalResponsibleId);
        if (internalResponsibleId == 0) return Missing<WorkflowManagedDestinationRow>();

        var relation = await OneAsync<WorkflowRelationRow>(new QueryOptions
        {
            DefaultAlias = radicacionAlias,
            TableName = dialect.RadicacionAliasLocalCrudTable("remit_dest_interno") + " responsable",
            RawSelect = "responsable.Relacion_Workflow AS WorkflowUserId",
            Filters = new()
            {
                ["responsable.id_Remit_Dest_Int"] = internalResponsibleId
            },
            Limit = 2
        }, cancellationToken).ConfigureAwait(false);
        if (!relation.IsReady) return ConvertResult<WorkflowRelationRow, WorkflowManagedDestinationRow>(relation);
        var workflowUserId = ToPositiveInt(relation.Value!.WorkflowUserId);
        if (workflowUserId == 0) return Missing<WorkflowManagedDestinationRow>();

        var destination = await OneAsync<DestinationProjectionRow>(new QueryOptions
        {
            DefaultAlias = workflowAlias,
            TableName = dialect.WorkflowCrudTable("usuario_workflow") + " usuario",
            RawSelect = "usuario.idU_suario AS WorkflowUserId, usuario.Grupos_Workflow_Id_Grupo AS WorkflowGroupId, usuario.Nombre_Usuario AS WorkflowUserName",
            Filters = new()
            {
                ["usuario.idU_suario"] = workflowUserId,
                ["usuario.ESTADO_USUARIO"] = 1
            },
            Limit = 2
        }, cancellationToken).ConfigureAwait(false);
        if (!destination.IsReady) return ConvertResult<DestinationProjectionRow, WorkflowManagedDestinationRow>(destination);
        var projected = destination.Value!;
        var workflowGroupId = ToPositiveInt(projected.WorkflowGroupId);
        if (ToPositiveInt(projected.WorkflowUserId) != workflowUserId || workflowGroupId == 0)
            return Missing<WorkflowManagedDestinationRow>();

        var activity = await OneAsync<ActivityRow>(new QueryOptions
        {
            DefaultAlias = workflowAlias,
            TableName = dialect.WorkflowCrudTable("grupos_workflow") + " grupo",
            RawSelect = "grupo.ID_ACTIVIDAD AS ActivityId, actividad.NOMBRE_ACTIVIDAD AS ActivityName",
            Joins =
            [
                $"INNER JOIN {dialect.WorkflowCrudTable("listado_actividades_workflow")} actividad ON actividad.ID_ACTIVIDAD = grupo.ID_ACTIVIDAD"
            ],
            Filters = new()
            {
                ["grupo.ID_GRUPO"] = workflowGroupId,
                ["grupo.Rutas_Workflow_id_Ruta"] = routeId
            },
            Limit = 2
        }, cancellationToken).ConfigureAwait(false);
        if (!activity.IsReady) return ConvertResult<ActivityRow, WorkflowManagedDestinationRow>(activity);
        var activityId = ToPositiveInt(activity.Value!.ActivityId);
        if (activityId == 0 || string.IsNullOrWhiteSpace(projected.WorkflowUserName)
            || string.IsNullOrWhiteSpace(activity.Value.ActivityName))
            return Missing<WorkflowManagedDestinationRow>();

        return new(WorkflowManagedRepositoryStatus.Ready,
            new WorkflowManagedDestinationRow(
                internalResponsibleId,
                workflowUserId,
                workflowGroupId,
                activityId,
                projected.WorkflowUserName.Trim(),
                activity.Value.ActivityName.Trim()));
    }

    private async Task<WorkflowManagedRepositoryResult<T>> OneAsync<T>(
        QueryOptions options, CancellationToken cancellationToken) where T : class
    {
        cancellationToken.ThrowIfCancellationRequested();
        var result = await crud.GetAllAsync<T>(options).ConfigureAwait(false);
        cancellationToken.ThrowIfCancellationRequested();
        EnsureSuccess(result.Success, result.Message);
        var rows = result.Data?.Take(2).ToArray() ?? [];
        return rows.Length switch
        {
            0 => Missing<T>(),
            1 => new(WorkflowManagedRepositoryStatus.Ready, rows[0]),
            _ => new(WorkflowManagedRepositoryStatus.Ambiguous, null)
        };
    }

    private static void EnsureSuccess(bool success, string? message)
    {
        if (!success) throw new InvalidOperationException(
            string.IsNullOrWhiteSpace(message) ? "Managed destination query failed." : message);
    }

    private static bool IsIdentifier(string? value) =>
        !string.IsNullOrWhiteSpace(value) && Identifier.IsMatch(value);

    private static int ToPositiveInt(object? value)
    {
        if (value is null || value is DBNull) return 0;
        try
        {
            var number = Convert.ToInt64(value, CultureInfo.InvariantCulture);
            return number is > 0 and <= int.MaxValue ? (int)number : 0;
        }
        catch (Exception)
        {
            return 0;
        }
    }

    private static WorkflowManagedRepositoryResult<T> Missing<T>() where T : class =>
        new(WorkflowManagedRepositoryStatus.Missing, null);

    private static WorkflowManagedRepositoryResult<T> Invalid<T>() where T : class =>
        new(WorkflowManagedRepositoryStatus.InvalidConfiguration, null);

    private static WorkflowManagedRepositoryResult<TTarget> ConvertResult<TSource, TTarget>(
        WorkflowManagedRepositoryResult<TSource> source)
        where TSource : class where TTarget : class => new(source.Status, null);

    private sealed class ResponsibleRow { public object? InternalResponsibleId { get; set; } }
    private sealed class WorkflowRelationRow { public object? WorkflowUserId { get; set; } }
    private sealed class DestinationProjectionRow
    {
        public object? WorkflowUserId { get; set; }
        public object? WorkflowGroupId { get; set; }
        public string WorkflowUserName { get; set; } = string.Empty;
    }
    private sealed class ActivityRow
    {
        public object? ActivityId { get; set; }
        public string ActivityName { get; set; } = string.Empty;
    }
}
