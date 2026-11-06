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

/// <summary>Capacidad explícita de aislamiento para impedir vínculos fantasma durante el envío inicial DA.</summary>
public interface IWorkflowMySqlInitialRadicacionSessionFactory
{
    /// <summary>Abre una única sesión serializable para Workflow y Radicación del mismo servidor.</summary>
    /// <param name="workflowAlias">Alias Workflow resuelto y verificado por el servidor.</param>
    /// <param name="cancellationToken">Cancelación de la apertura de conexión y transacción.</param>
    /// <returns>Sesión propietaria de una transacción serializable; el UoW controla commit y rollback.</returns>
    Task<IWorkflowMySqlTransactionSession> AbrirSesionEnvioInicialRadicacionAsync(
        string workflowAlias, CancellationToken cancellationToken);
}

/// <summary>
/// Opens the server-configured workflow alias once and owns the matching
/// MySqlTransaction. It never receives connection strings from a caller.
/// </summary>
public sealed class MySqlWorkflowTransactionSessionFactory : IWorkflowMySqlTransactionSessionFactory,
    IWorkflowMySqlInitialRadicacionSessionFactory
{
    private readonly IDbConnectionFactory _dbConnectionFactory;

    public MySqlWorkflowTransactionSessionFactory(IDbConnectionFactory dbConnectionFactory)
    {
        _dbConnectionFactory = dbConnectionFactory;
    }

    /// <summary>Conserva el aislamiento ReadCommitted de las terminaciones Workflow ordinarias y gestionadas.</summary>
    /// <param name="workflowAlias">Alias confiable de la conexión Workflow.</param>
    /// <param name="cancellationToken">Cancelación de la apertura.</param>
    /// <returns>Sesión transaccional ordinaria compatible con el contrato existente.</returns>
    public Task<IWorkflowMySqlTransactionSession> OpenAsync(string workflowAlias, CancellationToken cancellationToken) =>
        AbrirSesionWorkflowAsync(workflowAlias, IsolationLevel.ReadCommitted, cancellationToken);

    /// <summary>Abre la sesión serializable que protege de vínculos fantasma el envío inicial manual de Radicación.</summary>
    /// <param name="workflowAlias">Alias Workflow confiable de la topología elegible.</param>
    /// <param name="cancellationToken">Cancelación de la apertura.</param>
    /// <returns>Sesión MySQL de una sola conexión y transacción serializable.</returns>
    public Task<IWorkflowMySqlTransactionSession> AbrirSesionEnvioInicialRadicacionAsync(
        string workflowAlias, CancellationToken cancellationToken) =>
        AbrirSesionWorkflowAsync(workflowAlias, IsolationLevel.Serializable, cancellationToken);

    /// <summary>Abre y entrega una conexión/transacción del aislamiento elegido; libera recursos si la apertura falla.</summary>
    /// <param name="workflowAlias">Alias resuelto por el servidor.</param>
    /// <param name="aislamiento">Aislamiento interno fijado por el recorrido ordinario o de envío inicial.</param>
    /// <param name="cancellationToken">Cancelación de conexión y transacción.</param>
    /// <returns>Sesión MySQL propietaria de los recursos abiertos.</returns>
    private async Task<IWorkflowMySqlTransactionSession> AbrirSesionWorkflowAsync(
        string workflowAlias,
        IsolationLevel aislamiento,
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
                .BeginTransactionAsync(aislamiento, cancellationToken)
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

    /// <summary>Ejecuta la transición en una sola sesión y revierte fallos; el envío inicial manual usa aislamiento serializable.</summary>
    /// <param name="topology">Topología y necesidad de contexto DA acreditadas por el servidor.</param>
    /// <param name="operation">Operación que comparte conexión y transacción con todos sus repositorios.</param>
    /// <param name="cancellationToken">Cancelación de la operación completa.</param>
    /// <returns>Resultado confirmado, o propaga el error principal con evidencia de rollback/cleanup.</returns>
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

        var session = topology.RequiresManualRadicacionContext
            ? _sessionFactory is IWorkflowMySqlInitialRadicacionSessionFactory initialFactory
                ? await initialFactory.AbrirSesionEnvioInicialRadicacionAsync(topology.WorkflowAlias, cancellationToken).ConfigureAwait(false)
                : throw new InvalidOperationException("An initial Radicacion isolation capability is required.")
            : await _sessionFactory.OpenAsync(topology.WorkflowAlias, cancellationToken).ConfigureAwait(false);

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
