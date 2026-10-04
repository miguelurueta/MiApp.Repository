using System.Net.Mail;
using MiApp.Models.Models.Workflow.Terminar;
using MiApp.Repository.DataAccess;

namespace MiApp.Repository.Repositorio.Workflow.Terminar;

public interface IWorkflowTaskNotificationRecipientRepository
{
    Task<IReadOnlyList<WorkflowTaskNotificationRecipient>> ResolveIndividualAsync(
        int workflowUserId,
        string workflowAlias,
        CancellationToken cancellationToken);

    Task<IReadOnlyList<WorkflowTaskNotificationRecipient>> ResolveGroupAsync(
        int workflowGroupId,
        string workflowAlias,
        CancellationToken cancellationToken);
}

public sealed class WorkflowTaskNotificationRecipientRow
{
    public int WorkflowUserId { get; set; }
    public string? Email { get; set; }
    public string? DisplayName { get; set; }
}

public sealed class WorkflowTaskNotificationRecipientRepository(
    IDapperCrudEngine crud,
    IWorkflowDatabaseDialect dialect) : IWorkflowTaskNotificationRecipientRepository
{
    public async Task<IReadOnlyList<WorkflowTaskNotificationRecipient>> ResolveIndividualAsync(
        int workflowUserId,
        string workflowAlias,
        CancellationToken cancellationToken)
    {
        if (workflowUserId <= 0) throw new ArgumentOutOfRangeException(nameof(workflowUserId));
        ArgumentException.ThrowIfNullOrWhiteSpace(workflowAlias);

        cancellationToken.ThrowIfCancellationRequested();
        var result = await crud.GetAllAsync<WorkflowTaskNotificationRecipientRow>(new QueryOptions
        {
            DefaultAlias = workflowAlias,
            TableName = dialect.WorkflowCrudTable("usuario_workflow"),
            RawSelect = "idU_suario AS WorkflowUserId, Correo_Usuario AS Email, Nombre_Usuario AS DisplayName",
            Filters = new()
            {
                ["idU_suario"] = workflowUserId,
                ["ESTADO_USUARIO"] = 1
            },
            Limit = 2
        }).ConfigureAwait(false);
        cancellationToken.ThrowIfCancellationRequested();
        if (!result.Success)
            throw new InvalidOperationException("The Workflow notification recipient query failed.");

        var rows = result.Data?.Take(2).ToArray() ?? [];
        if (rows.Length != 1
            || rows[0].WorkflowUserId != workflowUserId
            || !TryNormalizeEmail(rows[0].Email, out var email))
            return [];

        return
        [
            new WorkflowTaskNotificationRecipient(
                workflowUserId,
                email,
                string.IsNullOrWhiteSpace(rows[0].DisplayName)
                    ? null
                    : rows[0].DisplayName.Trim())
        ];
    }

    public async Task<IReadOnlyList<WorkflowTaskNotificationRecipient>> ResolveGroupAsync(
        int workflowGroupId,
        string workflowAlias,
        CancellationToken cancellationToken)
    {
        if (workflowGroupId <= 0) throw new ArgumentOutOfRangeException(nameof(workflowGroupId));
        ArgumentException.ThrowIfNullOrWhiteSpace(workflowAlias);

        cancellationToken.ThrowIfCancellationRequested();
        var result = await crud.GetAllAsync<WorkflowTaskNotificationRecipientRow>(new QueryOptions
        {
            DefaultAlias = workflowAlias,
            TableName = $"{dialect.WorkflowCrudTable("grupos_workflow")} gw",
            RawSelect = "uw.idU_suario AS WorkflowUserId, uw.Correo_Usuario AS Email, uw.Nombre_Usuario AS DisplayName",
            Joins =
            [
                $"INNER JOIN {dialect.WorkflowCrudTable("usuario_workflow")} uw ON uw.Grupos_Workflow_Id_Grupo = gw.Id_Grupo"
            ],
            Filters = new()
            {
                ["gw.Id_Grupo"] = workflowGroupId,
                ["gw.Estado_Grupo"] = 1,
                ["uw.ESTADO_USUARIO"] = 1
            },
            OrderByFields = [new OrderByField { Column = "uw.idU_suario", Direction = "ASC" }]
        }).ConfigureAwait(false);
        cancellationToken.ThrowIfCancellationRequested();
        if (!result.Success)
            throw new InvalidOperationException("The Workflow group notification recipient query failed.");

        var emails = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        var recipients = new List<WorkflowTaskNotificationRecipient>();
        foreach (var row in result.Data ?? [])
        {
            if (row.WorkflowUserId <= 0
                || !TryNormalizeEmail(row.Email, out var email)
                || !emails.Add(email))
                continue;

            recipients.Add(new WorkflowTaskNotificationRecipient(
                row.WorkflowUserId,
                email,
                string.IsNullOrWhiteSpace(row.DisplayName)
                    ? null
                    : row.DisplayName.Trim()));
        }

        return recipients;
    }

    private static bool TryNormalizeEmail(string? value, out string email)
    {
        email = string.Empty;
        var normalized = value?.Trim();
        if (string.IsNullOrEmpty(normalized)
            || !MailAddress.TryCreate(normalized, out var address)
            || !string.Equals(address.Address, normalized, StringComparison.OrdinalIgnoreCase))
            return false;

        email = address.Address;
        return true;
    }
}
