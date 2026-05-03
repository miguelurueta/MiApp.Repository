using System.Data;
using MiApp.Models.Models.GestorDocumental.AlmacenamientoDocumental;

namespace MiApp.Repository.Repositorio.GestorDocumental.AlmacenamientoDocumental.Workflow
{
    public interface IWorkflowStorageLogRepository
    {
        Task<int> InsertAsync(
            WorkflowStorageLogModel model,
            IDbConnection connection,
            IDbTransaction transaction);
    }
}
