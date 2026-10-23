using System.Text.RegularExpressions;
using MiApp.Models.Models.Workflow.Terminar;
using MiApp.Repository.DataAccess;

namespace MiApp.Repository.Repositorio.Workflow.Terminar;

public interface IWorkflowTaskNotificationContextRepository
{
    Task<WorkflowTaskNotificationProjectionResult> ResolveAsync(
        TrustedWorkflowTaskNotificationReference reference,
        string workflowAlias,
        CancellationToken cancellationToken);
}

public sealed class WorkflowTaskNotificationStateRow
{
    public long TaskId { get; set; }
    public long CreatedStateId { get; set; }
    public int RouteId { get; set; }
    public int ActivityId { get; set; }
    public int? WorkflowUserId { get; set; }
    public string RouteName { get; set; } = string.Empty;
}

public sealed class WorkflowTaskNotificationFieldRow
{
    public string FieldName { get; set; } = string.Empty;
    public int IsRadicado { get; set; }
    public int IsTramite { get; set; }
    public int IsBeneficiary { get; set; }
}

public sealed class WorkflowTaskNotificationDataRow
{
    public string Radicado { get; set; } = string.Empty;
    public string Tramite { get; set; } = string.Empty;
    public string? Beneficiary { get; set; }
}

public sealed class WorkflowTaskNotificationGroupRow
{
    public int GroupId { get; set; }
    public string GroupName { get; set; } = string.Empty;
}

/// <summary>
/// Reads the committed task destination and its functional data exclusively
/// from trusted Workflow persistence. Dynamic identifiers are accepted only
/// after strict identifier validation.
/// </summary>
public sealed class WorkflowTaskNotificationContextRepository(
    IDapperCrudEngine crud,
    IWorkflowDatabaseDialect dialect) : IWorkflowTaskNotificationContextRepository
{
    private static readonly Regex Identifier = new(
        "^[A-Za-z_][A-Za-z0-9_]*$",
        RegexOptions.CultureInvariant | RegexOptions.Compiled);

    public async Task<WorkflowTaskNotificationProjectionResult> ResolveAsync(
        TrustedWorkflowTaskNotificationReference reference,
        string workflowAlias,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(reference);
        ArgumentException.ThrowIfNullOrWhiteSpace(workflowAlias);

        var state = await ReadExactAsync<WorkflowTaskNotificationStateRow>(new QueryOptions
        {
            DefaultAlias = workflowAlias,
            TableName = $"{dialect.WorkflowCrudTable("estados_tarea_workflow")} etw",
            RawSelect = "etw.Inicio_Tareas_Workflow_id_Tarea AS TaskId, etw.id_Estado AS CreatedStateId, etw.Inicio_Tareas_Workflow_Rutas_Workflow_id_Ruta AS RouteId, etw.Id_Actividad AS ActivityId, etw.Id_Usuario AS WorkflowUserId, rw.NOMBRE_RUTA AS RouteName",
            Joins =
            [
                $"INNER JOIN {dialect.WorkflowCrudTable("inicio_tareas_workflow")} itw ON itw.id_Tarea = etw.Inicio_Tareas_Workflow_id_Tarea AND itw.Rutas_Workflow_id_Ruta = etw.Inicio_Tareas_Workflow_Rutas_Workflow_id_Ruta",
                $"INNER JOIN {dialect.WorkflowCrudTable("rutas_workflow")} rw ON rw.ID_RUTA = etw.Inicio_Tareas_Workflow_Rutas_Workflow_id_Ruta"
            ],
            Filters = new()
            {
                ["etw.Inicio_Tareas_Workflow_id_Tarea"] = reference.TaskId,
                ["etw.id_Estado"] = reference.CreatedStateId
            },
            Limit = 2
        }, cancellationToken).ConfigureAwait(false);
        if (state.Status != WorkflowTaskNotificationProjectionStatus.Ready)
            return new(state.Status, null);
        if (!ValidIdentifier(state.Value!.RouteName)) return Invalid();

        var fieldResult = await crud.GetAllAsync<WorkflowTaskNotificationFieldRow>(new QueryOptions
        {
            DefaultAlias = workflowAlias,
            TableName = dialect.WorkflowCrudTable("configuracion_listado_ruta"),
            RawSelect = "Nombre_Campo AS FieldName, campo_radicado AS IsRadicado, campo_tramite AS IsTramite, Campo_beneficiario AS IsBeneficiary",
            Filters = new() { ["Rutas_Workflow_id_Ruta"] = state.Value.RouteId },
            RawConditions =
            [
                "AND (campo_radicado = @NotificationFieldFlag OR campo_tramite = @NotificationFieldFlag OR Campo_beneficiario = @NotificationFieldFlag)"
            ],
            RawParameters = new() { ["NotificationFieldFlag"] = 1 },
            Limit = 4
        }).ConfigureAwait(false);
        cancellationToken.ThrowIfCancellationRequested();
        if (!fieldResult.Success)
            throw WorkflowPersistenceFailure.From(fieldResult, WorkflowFailureOperation.ReadNotification);

        var fields = fieldResult.Data?.ToArray() ?? [];
        var radicadoFields = fields.Where(value => value.IsRadicado != 0).Take(2).ToArray();
        var tramiteFields = fields.Where(value => value.IsTramite != 0).Take(2).ToArray();
        var beneficiaryFields = fields.Where(value => value.IsBeneficiary != 0).Take(2).ToArray();
        if (radicadoFields.Length > 1 || tramiteFields.Length > 1 || beneficiaryFields.Length > 1)
            return Ambiguous();
        if (radicadoFields.Length == 0 || tramiteFields.Length == 0)
            return Invalid();

        var radicadoField = radicadoFields[0].FieldName;
        var tramiteField = tramiteFields[0].FieldName;
        var beneficiaryField = beneficiaryFields.SingleOrDefault()?.FieldName;
        if (!ValidIdentifier(radicadoField)
            || !ValidIdentifier(tramiteField)
            || (beneficiaryField is not null && !ValidIdentifier(beneficiaryField)))
            return Invalid();

        var data = await ReadExactAsync<WorkflowTaskNotificationDataRow>(new QueryOptions
        {
            DefaultAlias = workflowAlias,
            TableName = dialect.WorkflowCrudTable($"DAT_ADIC_TAR{state.Value.RouteName}"),
            RawSelect = $"{radicadoField} AS Radicado, {tramiteField} AS Tramite, {(beneficiaryField is null ? "NULL" : beneficiaryField)} AS Beneficiary",
            Filters = new() { ["INICIO_TAREAS_WORKFLOW_ID_TAREA"] = reference.TaskId },
            Limit = 2
        }, cancellationToken).ConfigureAwait(false);
        if (data.Status != WorkflowTaskNotificationProjectionStatus.Ready)
            return new(data.Status, null);
        if (string.IsNullOrWhiteSpace(data.Value!.Radicado)
            || string.IsNullOrWhiteSpace(data.Value.Tramite))
            return Invalid();

        int? workflowUserId = state.Value.WorkflowUserId is > 0
            ? state.Value.WorkflowUserId
            : null;
        int? workflowGroupId = null;
        string? destinationName = null;
        var destinationType = WorkflowTaskNotificationDestinationType.Individual;
        if (workflowUserId is null)
        {
            var group = await ReadExactAsync<WorkflowTaskNotificationGroupRow>(new QueryOptions
            {
                DefaultAlias = workflowAlias,
                TableName = dialect.WorkflowCrudTable("grupos_workflow"),
                RawSelect = "Id_Grupo AS GroupId, Nombre_Grupo AS GroupName",
                Filters = new()
                {
                    ["Rutas_Workflow_id_Ruta"] = state.Value.RouteId,
                    ["id_Actividad"] = state.Value.ActivityId,
                    ["Estado_Grupo"] = 1
                },
                Limit = 2
            }, cancellationToken).ConfigureAwait(false);
            if (group.Status != WorkflowTaskNotificationProjectionStatus.Ready)
                return new(group.Status, null);
            if (string.IsNullOrWhiteSpace(group.Value!.GroupName))
                return Invalid();

            workflowGroupId = group.Value.GroupId;
            destinationName = group.Value.GroupName.Trim();
            destinationType = WorkflowTaskNotificationDestinationType.Group;
        }

        var projection = new WorkflowTaskNotificationProjection(
            reference.TaskId,
            reference.CreatedStateId,
            state.Value.RouteId,
            state.Value.ActivityId,
            data.Value.Radicado.Trim(),
            data.Value.Tramite.Trim(),
            NullIfWhiteSpace(data.Value.Beneficiary),
            destinationType,
            workflowUserId,
            workflowGroupId,
            reference.EmailEnabled)
        {
            DestinationName = destinationName
        };
        return projection.HasConsistentDestination
            ? new(WorkflowTaskNotificationProjectionStatus.Ready, projection)
            : Invalid();
    }

    private async Task<ExactResult<T>> ReadExactAsync<T>(
        QueryOptions options,
        CancellationToken cancellationToken) where T : class
    {
        cancellationToken.ThrowIfCancellationRequested();
        var result = await crud.GetAllAsync<T>(options).ConfigureAwait(false);
        cancellationToken.ThrowIfCancellationRequested();
        if (!result.Success)
            throw WorkflowPersistenceFailure.From(result, WorkflowFailureOperation.ReadNotification);

        var rows = result.Data?.Take(2).ToArray() ?? [];
        return rows.Length switch
        {
            0 => new(WorkflowTaskNotificationProjectionStatus.Missing, null),
            1 => new(WorkflowTaskNotificationProjectionStatus.Ready, rows[0]),
            _ => new(WorkflowTaskNotificationProjectionStatus.Ambiguous, null)
        };
    }

    private static bool ValidIdentifier(string? value) =>
        !string.IsNullOrWhiteSpace(value) && Identifier.IsMatch(value);

    private static string? NullIfWhiteSpace(string? value) =>
        string.IsNullOrWhiteSpace(value) ? null : value.Trim();

    private static WorkflowTaskNotificationProjectionResult Invalid() =>
        new(WorkflowTaskNotificationProjectionStatus.InvalidConfiguration, null);

    private static WorkflowTaskNotificationProjectionResult Ambiguous() =>
        new(WorkflowTaskNotificationProjectionStatus.Ambiguous, null);

    private sealed record ExactResult<T>(
        WorkflowTaskNotificationProjectionStatus Status,
        T? Value) where T : class;
}
