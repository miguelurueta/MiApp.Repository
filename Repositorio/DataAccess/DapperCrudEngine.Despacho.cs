using MiApp.Repository.Repositorio.DataAccess;

namespace MiApp.Repository.DataAccess;

public partial class DapperCrudEngine
{
    public Task<QueryResult<int>> InsertDispatchAtomicAsync(QueryOptions outbox, QueryOptions idempotency,
        QueryOptions initialState, CancellationToken cancellationToken = default)
        => InsertDispatchWithAttachmentsAtomicAsync(outbox, idempotency, initialState, [], cancellationToken);
}
