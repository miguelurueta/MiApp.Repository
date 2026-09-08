using MiApp.Repository.DataAccess;

namespace MiApp.Repository.Repositorio.Workflow.Terminar;

public sealed record WorkflowActivityMetadata(
    int ActivityId,
    int GeneralActivityId,
    string ActivityType,
    string ActivityTypeName,
    int ActivityGrouping,
    bool IsFinalMarker);

public interface IWorkflowActivityMetadataRepository
{
    Task<IReadOnlyList<WorkflowActivityMetadata>> FindAsync(
        int activityId,
        string workflowAlias,
        CancellationToken cancellationToken);
}

/// <summary>
/// Reads the physical activity/general-activity relationship. The result does
/// not classify Automatic, Final or Reassignment; consumers use the general
/// activity name only for Normal destination policies.
/// </summary>
public sealed class WorkflowActivityMetadataRepository(
    IDapperCrudEngine crud,
    IWorkflowDatabaseDialect dialect) : IWorkflowActivityMetadataRepository
{
    public async Task<IReadOnlyList<WorkflowActivityMetadata>> FindAsync(
        int activityId,
        string workflowAlias,
        CancellationToken cancellationToken)
    {
        if (activityId <= 0)
        {
            throw new ArgumentOutOfRangeException(nameof(activityId));
        }

        if (string.IsNullOrWhiteSpace(workflowAlias))
        {
            throw new ArgumentException("A trusted Workflow alias is required.", nameof(workflowAlias));
        }

        cancellationToken.ThrowIfCancellationRequested();
        var result = await crud.GetAllAsync<WorkflowActivityMetadata>(new QueryOptions
        {
            DefaultAlias = workflowAlias,
            TableName = $"{dialect.WorkflowCrudTable("listado_actividades_workflow")} law",
            RawSelect = "law.Id_Actividad AS ActivityId, agw.Id_Actividad_General AS GeneralActivityId, agw.Tipo_Actividad AS ActivityType, agw.Nombre_tipo_actividad AS ActivityTypeName, agw.Agrupacion_actividad AS ActivityGrouping, law.actividad_final AS IsFinalMarker",
            Joins =
            [
                $"INNER JOIN {dialect.WorkflowCrudTable("actividades_generales_workflow")} agw ON agw.Id_Actividad_General = law.Actividades_Generales_Workflow_Id_Actividad_General"
            ],
            Filters = new() { ["Id_Actividad"] = activityId },
            Limit = 2
        }).ConfigureAwait(false);
        cancellationToken.ThrowIfCancellationRequested();
        if (!result.Success)
            throw new InvalidOperationException("The Workflow activity metadata query failed.");
        return result.Data.ToArray();
    }
}
