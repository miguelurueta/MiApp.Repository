using MiApp.Models.Models.Workflow.Terminar;
using MiApp.Repository.DataAccess;

namespace MiApp.Repository.Repositorio.Workflow.Terminar;

public sealed record WorkflowActivityMetadata
{
    public WorkflowActivityMetadata()
    {
    }

    public WorkflowActivityMetadata(
        int activityId,
        int generalActivityId,
        string activityType,
        string activityTypeName,
        int activityGrouping,
        bool isFinalMarker)
    {
        ActivityId = activityId;
        GeneralActivityId = generalActivityId;
        ActivityType = activityType;
        ActivityTypeName = activityTypeName;
        ActivityGrouping = activityGrouping;
        IsFinalMarker = isFinalMarker;
    }

    public int ActivityId { get; set; }
    public int GeneralActivityId { get; set; }
    public string ActivityType { get; set; } = string.Empty;
    public string ActivityTypeName { get; set; } = string.Empty;
    public int ActivityGrouping { get; set; }
    public bool IsFinalMarker { get; set; }
}

public enum WorkflowFinalActivityResolutionStatus
{
    Found = 1,
    Missing = 2,
    Ambiguous = 3
}

public sealed record WorkflowFinalActivityResolution(
    WorkflowFinalActivityResolutionStatus Status,
    WorkflowActivityMetadata? Activity,
    int MatchCount)
{
    public bool IsFound => Status == WorkflowFinalActivityResolutionStatus.Found && Activity is not null;
}

public interface IWorkflowActivityMetadataRepository
{
    Task<IReadOnlyList<WorkflowActivityMetadata>> FindAsync(
        int activityId,
        string workflowAlias,
        CancellationToken cancellationToken);

    Task<WorkflowFinalActivityResolution> ResolveFinalByRouteAsync(
        int routeId,
        string workflowAlias,
        CancellationToken cancellationToken);
}

/// <summary>
/// Reads trusted activity metadata and resolves the route-scoped canonical
/// final marker. It does not infer operations from names or missing connectors.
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
            throw WorkflowPersistenceFailure.From(result, WorkflowFailureOperation.ReadActivity);
        return result.Data.ToArray();
    }

    public async Task<WorkflowFinalActivityResolution> ResolveFinalByRouteAsync(
        int routeId,
        string workflowAlias,
        CancellationToken cancellationToken)
    {
        if (routeId <= 0)
        {
            throw new ArgumentOutOfRangeException(nameof(routeId));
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
            Filters = new()
            {
                ["Rutas_Workflow_id_Ruta"] = routeId,
                ["actividad_final"] = 1
            },
            Limit = 2
        }).ConfigureAwait(false);
        cancellationToken.ThrowIfCancellationRequested();

        if (!result.Success)
        {
            throw WorkflowPersistenceFailure.From(result, WorkflowFailureOperation.ReadFinalActivity);
        }

        var matches = result.Data.Take(2).ToArray();
        return matches.Length switch
        {
            0 => new WorkflowFinalActivityResolution(
                WorkflowFinalActivityResolutionStatus.Missing, null, 0),
            1 => new WorkflowFinalActivityResolution(
                WorkflowFinalActivityResolutionStatus.Found, matches[0], 1),
            _ => new WorkflowFinalActivityResolution(
                WorkflowFinalActivityResolutionStatus.Ambiguous, null, matches.Length)
        };
    }
}
