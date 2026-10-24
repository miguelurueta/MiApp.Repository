namespace MiApp.Repository.Repositorio.DataAccess;

// Server-only diagnostic context. Never attach this object to an HTTP response or log it.
public sealed class DatabaseOperationDiagnostics
{
    public string Operation { get; private set; } = "database-operation";
    public Exception? Cause { get; private set; }
    public bool Failed { get; private set; }
    public bool CommitConfirmed { get; private set; }
    public bool CommitAttempted { get; private set; }
    public List<(string Operation, Exception Cause)> Secondary { get; } = [];

    public void Capture(string operation, Exception? cause)
    {
        if (!Failed) { Operation = operation; Cause = cause; Failed = true; }
    }
    public void CaptureSecondary(string operation, Exception cause)
    {
        if (!Failed) Capture(operation, cause);
        else Secondary.Add((operation, cause));
    }
    public void AttemptCommit() => CommitAttempted = true;
    public void ConfirmCommit() => CommitConfirmed = true;
    public void ThrowIfFailed()
    {
        if (Failed) throw new DatabaseOperationDiagnosticException(this);
    }
}

public sealed class DatabaseOperationDiagnosticException : Exception
{
    public DatabaseOperationDiagnostics Diagnostic { get; }
    public DatabaseOperationDiagnosticException(DatabaseOperationDiagnostics diagnostic)
        : base("Database operation failed; use controlled diagnostic projection.", diagnostic.Cause)
        => Diagnostic = diagnostic;
}
