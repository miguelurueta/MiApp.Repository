using MiApp.Models.Models.Workflow.Terminar;
using MiApp.Repository.DataAccess;

namespace MiApp.Repository.Repositorio.Workflow.Terminar;

internal static class WorkflowPersistenceFailure
{
    public static WorkflowPersistenceFailureException From<T>(QueryResult<T> result, WorkflowFailureOperation operation) =>
        new(operation, result.Cause, result.Success
            ? WorkflowFailureCause.PersistenceContract
            : result.ErrorKind == DatabaseErrorKind.DuplicateKey
                ? WorkflowFailureCause.DuplicateKey
                : WorkflowFailureCause.Unknown);
}
