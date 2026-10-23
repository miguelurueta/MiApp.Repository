using System.Data;
using Microsoft.Data.SqlClient;
using MiApp.Models.Models.Workflow.Terminar;
using MiApp.Repository.Repositorio.DataAccess;

namespace MiApp.Repository.Repositorio.Workflow.Terminar;

public interface IWorkflowSqlServerTransactionSession : IWorkflowTransactionSession
{
    IDbConnection Connection { get; }
    IDbTransaction Transaction { get; }
    Task CommitAsync(CancellationToken cancellationToken);
    Task RollbackAsync(CancellationToken cancellationToken);
}

public interface IWorkflowSqlServerTransactionSessionFactory
{
    Task<IWorkflowSqlServerTransactionSession> OpenAsync(string workflowAlias, CancellationToken cancellationToken);
}

public sealed class SqlServerWorkflowTransactionSessionFactory : IWorkflowSqlServerTransactionSessionFactory
{
    private readonly IDbConnectionFactory _connectionFactory;

    public SqlServerWorkflowTransactionSessionFactory(IDbConnectionFactory connectionFactory) => _connectionFactory = connectionFactory;

    public async Task<IWorkflowSqlServerTransactionSession> OpenAsync(string workflowAlias, CancellationToken cancellationToken)
    {
        var opened = await _connectionFactory.GetOpenConnectionAsync(workflowAlias).ConfigureAwait(false);
        if (opened is not SqlConnection connection)
        {
            if (opened is IAsyncDisposable asyncOpened) await asyncOpened.DisposeAsync().ConfigureAwait(false); else opened.Dispose();
            throw new InvalidOperationException("Atomic workflow transitions require a SQL Server connection.");
        }

        try
        {
            var transaction = (SqlTransaction)await connection.BeginTransactionAsync(IsolationLevel.ReadCommitted, cancellationToken).ConfigureAwait(false);
            return new SqlServerWorkflowTransactionSession(connection, transaction);
        }
        catch
        {
            await connection.DisposeAsync().ConfigureAwait(false);
            throw;
        }
    }
}

public sealed class SqlServerWorkflowTransitionUnitOfWork : IWorkflowTransitionUnitOfWork
{
    private readonly IWorkflowSqlServerTransactionSessionFactory _sessionFactory;

    public SqlServerWorkflowTransitionUnitOfWork(IWorkflowSqlServerTransactionSessionFactory sessionFactory) => _sessionFactory = sessionFactory;

    public async Task<T> ExecuteAsync<T>(WorkflowAtomicTopology topology, Func<WorkflowTransitionScope, CancellationToken, Task<T>> operation, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(topology);
        ArgumentNullException.ThrowIfNull(operation);
        if (string.IsNullOrWhiteSpace(topology.WorkflowAlias) || !topology.IsSingleConnectionEligible)
            throw new InvalidOperationException("The workflow topology is not eligible for an atomic transition.");

        var session = await _sessionFactory.OpenAsync(topology.WorkflowAlias, cancellationToken).ConfigureAwait(false);
        Exception? primaryFailure = null;
        try
        {
            var result = await operation(new WorkflowTransitionScope(session.Connection, session.Transaction), cancellationToken).ConfigureAwait(false);
            cancellationToken.ThrowIfCancellationRequested();
            await session.CommitAsync(cancellationToken).ConfigureAwait(false);
            return result;
        }
        catch (SqlException exception) when (exception.Number is 1205 or 1222)
        {
            primaryFailure = exception;
            try { await session.RollbackAsync(CancellationToken.None).ConfigureAwait(false); } catch { exception.Data[WorkflowFailureEvidence.RollbackFailedKey] = true; }
            throw new WorkflowTransitionConcurrencyException(exception);
        }
        catch (Exception exception)
        {
            primaryFailure = exception;
            try { await session.RollbackAsync(CancellationToken.None).ConfigureAwait(false); } catch { exception.Data[WorkflowFailureEvidence.RollbackFailedKey] = true; }
            throw;
        }
        finally
        {
            try { await session.DisposeAsync().ConfigureAwait(false); }
            catch when (primaryFailure is not null)
            { primaryFailure.Data[WorkflowFailureEvidence.CleanupFailedKey] = true; }
        }
    }
}

internal sealed class SqlServerWorkflowTransactionSession : IWorkflowSqlServerTransactionSession
{
    private readonly SqlConnection _connection;
    private readonly SqlTransaction _transaction;
    private bool _completed;

    public SqlServerWorkflowTransactionSession(SqlConnection connection, SqlTransaction transaction) { _connection = connection; _transaction = transaction; }
    public IDbConnection Connection => _connection;
    public IDbTransaction Transaction => _transaction;
    public async Task CommitAsync(CancellationToken cancellationToken) { if (_completed) throw new InvalidOperationException("The workflow transaction has already completed."); await _transaction.CommitAsync(cancellationToken).ConfigureAwait(false); _completed = true; }
    public async Task RollbackAsync(CancellationToken cancellationToken) { if (_completed) return; await _transaction.RollbackAsync(cancellationToken).ConfigureAwait(false); _completed = true; }
    public async ValueTask DisposeAsync() { await _transaction.DisposeAsync().ConfigureAwait(false); await _connection.DisposeAsync().ConfigureAwait(false); }
}
