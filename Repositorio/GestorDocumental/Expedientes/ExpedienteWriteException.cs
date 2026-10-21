using MySql.Data.MySqlClient;

namespace MiApp.Repository.Repositorio.GestorDocumental.Expedientes;

public enum ExpedientePersistenceCause
{
    Unknown, ColumnUnavailable, TableUnavailable, PermissionDenied, DuplicateKey,
    IntegrityConstraint, ValueTooLong, Concurrency
}

/// <summary>Internal persistence context. Causes must never be serialized or logged verbatim.</summary>
public sealed class ExpedienteWriteException : InvalidOperationException
{
    public string Operation { get; }
    public string TechnicalCode { get; }
    public string? Stage => Operation switch
    {
        "resolve-lookup" => "lookup",
        "open-connection" or "begin-transaction" or "read-sequence" or "insert-expediente"
            or "update-sequence" or "insert-audit" or "initialize-xml" or "commit"
            or "release-resources" => "transaction",
        _ => null
    };
    public Exception? RollbackFailure { get; internal set; }
    public Exception? CompensationFailure { get; internal set; }
    private readonly List<Exception> _cleanupFailures = [];
    public IReadOnlyList<Exception> CleanupFailures => _cleanupFailures.AsReadOnly();
    internal void RecordCleanupFailure(Exception cause) => _cleanupFailures.Add(cause);

    public ExpedienteWriteException(string operation, string technicalCode, Exception? cause = null,
        Exception? compensationFailure = null)
        : base(technicalCode, cause)
    {
        Operation = operation;
        TechnicalCode = technicalCode;
        CompensationFailure = compensationFailure;
    }

    public static ExpedientePersistenceCause ClassifyProviderCause(Exception exception)
    {
        for (Exception? current = exception; current is not null; current = current.InnerException)
        {
            if (current is not MySqlException mysql) continue;
            return mysql.Number switch
            {
                1054 => ExpedientePersistenceCause.ColumnUnavailable,
                1146 => ExpedientePersistenceCause.TableUnavailable,
                1044 or 1045 or 1142 or 1143 => ExpedientePersistenceCause.PermissionDenied,
                1062 => ExpedientePersistenceCause.DuplicateKey,
                1451 or 1452 => ExpedientePersistenceCause.IntegrityConstraint,
                1406 => ExpedientePersistenceCause.ValueTooLong,
                1205 or 1213 => ExpedientePersistenceCause.Concurrency,
                _ => ExpedientePersistenceCause.Unknown
            };
        }
        return ExpedientePersistenceCause.Unknown;
    }
}
