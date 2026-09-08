namespace MiApp.Repository.Repositorio.Workflow.RutaTrabajo
{
    /// <summary>
    /// Consulta la ruta efectiva asociada a una tarea existente de Workflow.
    /// </summary>
    public interface IWorkflowRouteLookupRepository
    {
        Task<int?> ResolveByTaskAsync(long idTareaWorkflow, string workflowAlias);
    }
}
