using System.Data;
using MiApp.Models.Models.Workflow.Terminar;
using MiApp.Repository.Repositorio.DataAccess;
using MySql.Data.MySqlClient;

namespace MiApp.Repository.Repositorio.Workflow.Terminar;

/// <summary>
/// The only connection and transaction that a workflow transition can use.
/// Specialized repositories receive this scope; they must never create a
/// connection or transaction of their own.
/// </summary>
public sealed class WorkflowTransitionScope
{
    internal WorkflowTransitionScope(IDbConnection connection, IDbTransaction transaction)
    {
        Connection = connection;
        Transaction = transaction;
    }

    public IDbConnection Connection { get; }
    public IDbTransaction Transaction { get; }
}

public interface IWorkflowTransitionUnitOfWork
{
    Task<T> ExecuteAsync<T>(
        WorkflowAtomicTopology topology,
        Func<WorkflowTransitionScope, CancellationToken, Task<T>> operation,
        CancellationToken cancellationToken);
}

/// <summary>
/// Provider-neutral signal raised after the database aborts a transition due
/// to lock contention. The service maps it to a sanitized concurrency result.
/// </summary>
public sealed class WorkflowTransitionConcurrencyException : InvalidOperationException
{
    public WorkflowTransitionConcurrencyException(Exception innerException)
        : base("The workflow transition encountered a concurrency conflict.", innerException)
    {
    }
}

/// <summary>
/// Internal transactional resource contract. It keeps the unit of work testable
/// without substituting the production MySqlConnection/MySqlTransaction pair.
/// </summary>
public interface IWorkflowTransactionSession : IAsyncDisposable
{
    IDbConnection Connection { get; }
    IDbTransaction Transaction { get; }
    Task CommitAsync(CancellationToken cancellationToken);
    Task RollbackAsync(CancellationToken cancellationToken);
}

public interface IWorkflowMySqlTransactionSession : IWorkflowTransactionSession
{
}

public interface IWorkflowMySqlTransactionSessionFactory
{
    Task<IWorkflowMySqlTransactionSession> OpenAsync(
        string workflowAlias,
        CancellationToken cancellationToken);
}

/// <summary>
/// Opens the server-configured workflow alias once and owns the matching
/// MySqlTransaction. It never receives connection strings from a caller.
/// </summary>
public sealed class MySqlWorkflowTransactionSessionFactory : IWorkflowMySqlTransactionSessionFactory
{
    private readonly IDbConnectionFactory _dbConnectionFactory;

    public MySqlWorkflowTransactionSessionFactory(IDbConnectionFactory dbConnectionFactory)
    {
        _dbConnectionFactory = dbConnectionFactory;
    }

    public async Task<IWorkflowMySqlTransactionSession> OpenAsync(
        string workflowAlias,
        CancellationToken cancellationToken)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(workflowAlias);
        cancellationToken.ThrowIfCancellationRequested();

        IDbConnection? openedConnection = null;

        try
        {
            openedConnection = await _dbConnectionFactory
                .GetOpenConnectionAsync(workflowAlias)
                .ConfigureAwait(false);

            cancellationToken.ThrowIfCancellationRequested();

            if (openedConnection is not MySqlConnection mySqlConnection)
            {
                throw new InvalidOperationException(
                    "Atomic workflow transitions require a MySQL connection.");
            }

            var rawTransaction = await mySqlConnection
                .BeginTransactionAsync(IsolationLevel.ReadCommitted, cancellationToken)
                .ConfigureAwait(false);

            if (rawTransaction is not MySqlTransaction mySqlTransaction)
            {
                await rawTransaction.DisposeAsync().ConfigureAwait(false);
                throw new InvalidOperationException(
                    "Atomic workflow transitions require a MySQL transaction.");
            }

            openedConnection = null;
            return new MySqlWorkflowTransactionSession(mySqlConnection, mySqlTransaction);
        }
        catch
        {
            await DisposeConnectionAsync(openedConnection).ConfigureAwait(false);
            throw;
        }
    }

    private static async ValueTask DisposeConnectionAsync(IDbConnection? connection)
    {
        if (connection is IAsyncDisposable asyncDisposable)
        {
            await asyncDisposable.DisposeAsync().ConfigureAwait(false);
            return;
        }

        connection?.Dispose();
    }
}

public sealed class MySqlWorkflowTransitionUnitOfWork : IWorkflowTransitionUnitOfWork
{
    private readonly IWorkflowMySqlTransactionSessionFactory _sessionFactory;

    public MySqlWorkflowTransitionUnitOfWork(
        IWorkflowMySqlTransactionSessionFactory sessionFactory)
    {
        _sessionFactory = sessionFactory;
    }

    public async Task<T> ExecuteAsync<T>(
        WorkflowAtomicTopology topology,
        Func<WorkflowTransitionScope, CancellationToken, Task<T>> operation,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(topology);
        ArgumentNullException.ThrowIfNull(operation);

        if (string.IsNullOrWhiteSpace(topology.WorkflowAlias)
            || !topology.IsSingleConnectionEligible)
        {
            throw new InvalidOperationException(
                "The workflow topology is not eligible for an atomic transition.");
        }

        cancellationToken.ThrowIfCancellationRequested();

        var session = await _sessionFactory
            .OpenAsync(topology.WorkflowAlias, cancellationToken)
            .ConfigureAwait(false);

        var scope = new WorkflowTransitionScope(session.Connection, session.Transaction);
        Exception? primaryFailure = null;

        try
        {
            var result = await operation(scope, cancellationToken).ConfigureAwait(false);
            cancellationToken.ThrowIfCancellationRequested();
            await session.CommitAsync(cancellationToken).ConfigureAwait(false);
            return result;
        }
        catch (MySqlException exception) when (exception.Number is 1205 or 1213)
        {
            primaryFailure = exception;
            await RollbackAfterFailureAsync(session, exception).ConfigureAwait(false);
            throw new WorkflowTransitionConcurrencyException(exception);
        }
        catch (Exception exception)
        {
            primaryFailure = exception;
            await RollbackAfterFailureAsync(session, exception).ConfigureAwait(false);
            throw;
        }
        finally
        {
            try { await session.DisposeAsync().ConfigureAwait(false); }
            catch when (primaryFailure is not null)
            { primaryFailure.Data[WorkflowFailureEvidence.CleanupFailedKey] = true; }
        }
    }

    private static async Task RollbackAfterFailureAsync(IWorkflowMySqlTransactionSession session, Exception primary)
    {
        try
        {
            await session.RollbackAsync(CancellationToken.None).ConfigureAwait(false);
        }
        catch
        {
            primary.Data[WorkflowFailureEvidence.RollbackFailedKey] = true;
        }
    }
}

internal sealed class MySqlWorkflowTransactionSession : IWorkflowMySqlTransactionSession
{
    private readonly MySqlConnection _connection;
    private readonly MySqlTransaction _transaction;
    private bool _completed;

    public MySqlWorkflowTransactionSession(
        MySqlConnection connection,
        MySqlTransaction transaction)
    {
        _connection = connection;
        _transaction = transaction;
    }

    public IDbConnection Connection => _connection;
    public IDbTransaction Transaction => _transaction;

    public async Task CommitAsync(CancellationToken cancellationToken)
    {
        EnsureActive();
        await _transaction.CommitAsync(cancellationToken).ConfigureAwait(false);
        _completed = true;
    }

    public async Task RollbackAsync(CancellationToken cancellationToken)
    {
        if (_completed)
        {
            return;
        }

        await _transaction.RollbackAsync(cancellationToken).ConfigureAwait(false);
        _completed = true;
    }

    public async ValueTask DisposeAsync()
    {
        await _transaction.DisposeAsync().ConfigureAwait(false);
        await _connection.DisposeAsync().ConfigureAwait(false);
    }

    private void EnsureActive()
    {
        if (_completed)
        {
            throw new InvalidOperationException("The workflow transaction has already completed.");
        }
    }
}
