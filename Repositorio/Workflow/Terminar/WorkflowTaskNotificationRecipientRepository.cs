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
