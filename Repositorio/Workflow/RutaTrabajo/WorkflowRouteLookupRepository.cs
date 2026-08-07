using MiApp.Repository.DataAccess;
using MiApp.Models.Models.Workflow.RutaTrabajo;

namespace MiApp.Repository.Repositorio.Workflow.RutaTrabajo
{
    public sealed class WorkflowRouteLookupRepository : IWorkflowRouteLookupRepository
    {
        private readonly IDapperCrudEngine _engine;

        public WorkflowRouteLookupRepository(IDapperCrudEngine engine) => _engine = engine;

        public async Task<int?> ResolveByTaskAsync(long idTareaWorkflow, string workflowAlias)
        {
            if (idTareaWorkflow <= 0 || string.IsNullOrWhiteSpace(workflowAlias)) return null;
            var result = await _engine.GetAllAsync<InicioTareasWorkflow>(new QueryOptions
            {
                TableName = "INICIO_TAREAS_WORKFLOW",
                Columns = ["Rutas_Workflow_id_Ruta"],
                Filters = new Dictionary<string, object> { ["ID_TAREA"] = idTareaWorkflow },
                Limit = 1,
                DefaultAlias = workflowAlias.Trim()
            });
            var route = result.Success ? result.Data?.FirstOrDefault()?.Rutas_Workflow_id_Ruta : null;
            return route.HasValue && route.Value > 0 ? route : null;
        }
    }
}
