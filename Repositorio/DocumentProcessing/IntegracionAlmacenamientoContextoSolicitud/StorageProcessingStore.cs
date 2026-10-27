using System.Data;
using System.Reflection;
using System.Text.RegularExpressions;
using MiApp.Models.Models.DocumentProcessing.IntegracionAlmacenamientoContextoSolicitud;
using MiApp.Repository.DataAccess;
using MiApp.Repository.Repositorio.DataAccess;

namespace MiApp.Repository.Repositorio.DocumentProcessing.IntegracionAlmacenamientoContextoSolicitud;

// Internal persistence only. All table/column identifiers originate from the fixed module models.
public sealed class StorageProcessingStore(IDbConnectionFactory connections, IDapperCrudEngine reads)
{
    private IDapperCrudTransactionalEngine Writes => reads as IDapperCrudTransactionalEngine
        ?? throw new StorageProcessingException("STORAGE_PROCESSING_TRANSACTION_ENGINE_REQUIRED");
    public async Task<T> Transaction<T>(StorageProcessingScope scope, Func<Session, Task<T>> work, CancellationToken token = default)
    {
        StorageProcessingCanonicalIdentity.Required(scope.ScopeKey, 120);
        if (!connections.GetAvailableAliases().Contains(scope.Alias, StringComparer.OrdinalIgnoreCase))
            throw new StorageProcessingException("STORAGE_PROCESSING_ALIAS_UNKNOWN");
        if (!string.Equals(connections.ProviderBsd(), "mysql", StringComparison.OrdinalIgnoreCase))
            throw new StorageProcessingException("STORAGE_PROCESSING_PROVIDER_UNSUPPORTED");
        token.ThrowIfCancellationRequested();
        using var connection = await connections.GetOpenConnectionAsync(scope.Alias).ConfigureAwait(false);
        using var transaction = connection.BeginTransaction(IsolationLevel.ReadCommitted);
        var diagnostics = new DatabaseOperationDiagnostics();
        try
        {
            var result = await work(new Session(scope, reads, Writes, connection, transaction, token)).ConfigureAwait(false);
            token.ThrowIfCancellationRequested();
            diagnostics.AttemptCommit();
            transaction.Commit();
            diagnostics.ConfirmCommit();
            return result;
        }
        catch (Exception primary)
        {
            diagnostics.Capture("storage-processing.transaction", primary);
            try { transaction.Rollback(); }
            catch (Exception secondary) { diagnostics.CaptureSecondary("storage-processing.rollback", secondary); }
            throw new DatabaseOperationDiagnosticException(diagnostics);
        }
    }
    // The caller owns this transaction: never commit, rollback, dispose or replace its connection.
    public Task<T> Enlist<T>(StorageProcessingScope scope, IDbConnection connection, IDbTransaction transaction,
        Func<Session, Task<T>> work, CancellationToken token = default)
    {
        StorageProcessingCanonicalIdentity.Required(scope.ScopeKey, 120);
        if (!connections.GetAvailableAliases().Contains(scope.Alias, StringComparer.OrdinalIgnoreCase)
            || !string.Equals(connections.ProviderBsd(), "mysql", StringComparison.OrdinalIgnoreCase)
            || connection.State != ConnectionState.Open || !ReferenceEquals(transaction.Connection, connection))
            throw new StorageProcessingException("STORAGE_PROCESSING_TRANSACTION_INVALID");
        token.ThrowIfCancellationRequested();
        return work(new Session(scope, reads, Writes, connection, transaction, token));
    }
    public static bool IsDuplicate(Exception ex) =>
        ex is DatabaseOperationDiagnosticException diagnostic
        && diagnostic.Diagnostic.Cause is StorageProcessingException { Code: "STORAGE_PROCESSING_DUPLICATE" };
    public static string Column(string property) => Regex.Replace(property, "([a-z0-9])([A-Z])", "$1_$2").ToLowerInvariant();

    public sealed class Session(StorageProcessingScope scope, IDapperCrudEngine reads,
        IDapperCrudTransactionalEngine writes, IDbConnection connection, IDbTransaction transaction, CancellationToken token)
    {
        private static readonly HashSet<string> Tables = ["policy", "policy_audit", "manifest", "manifest_file", "intent", "extraction_link", "retention_reference"];
        private static string Table(string table) => Tables.Contains(table)
            ? "ra_docproc_storage_" + table : throw new StorageProcessingException("STORAGE_PROCESSING_TABLE_INVALID");
        public async Task<T[]> Rows<T>(string table, Dictionary<string, object> filters, bool locked = false, int limit = 100, long? afterId = null, bool descending = false) where T : class
        {
            token.ThrowIfCancellationRequested();
            if (limit is < 1 or > 1000) throw new StorageProcessingException("STORAGE_PROCESSING_LIMIT_INVALID");
            if (typeof(T).GetProperty("ScopeKey") is not null) filters["scope_key"] = scope.ScopeKey;
            var query = new QueryOptions {
                TableName = Table(table), DefaultAlias = scope.Alias, Filters = filters, Limit = limit,
                OrderByFields = [new() { Column = "id", Direction = descending ? "DESC" : "ASC" }],
                RawParameters = afterId.HasValue ? new() { ["id"] = afterId.Value } : new(),
                AdvancedFilters = afterId.HasValue ? [new() { Column = "id", Operators = ">", Value = afterId.Value }] : [],
                RawSelect = string.Join(",", typeof(T).GetProperties().Select(p => Column(p.Name) + " AS " + p.Name))
            };
            var result = await reads.GetAllBeginTransAsync<T>(query, connection, transaction, locked).ConfigureAwait(false);
            Ensure(result);
            return result.Data.ToArray();
        }
        public async Task<bool> DocumentExists(StorageProcessingIdentity identity)
        {
            if (identity.Scope != scope || !Regex.IsMatch(identity.Cabinet, @"\A[A-Za-z0-9_]{1,80}\z"))
                throw new StorageProcessingException("STORAGE_PROCESSING_IDENTITY_INVALID");
            var result = await reads.GetAllBeginTransAsync<DocumentRow>(new QueryOptions {
                TableName = identity.Cabinet, DefaultAlias = scope.Alias, RawSelect = "ID AS Id",
                Filters = new() { ["ID"] = identity.DocumentId }, Limit = 1
            }, connection, transaction, true).ConfigureAwait(false);
            Ensure(result); return result.Data.Any();
        }
        public sealed class DocumentRow { public long Id { get; set; } }
        public async Task<T?> Existing<T>(string table, string select, long id) where T : class
        {
            if (table is not ("ra_docproc_job" or "ra_docproc_artifact")) throw new StorageProcessingException("STORAGE_PROCESSING_TABLE_INVALID");
            var result = await reads.GetAllBeginTransAsync<T>(new QueryOptions {
                TableName = table, DefaultAlias = scope.Alias, RawSelect = select, Filters = new() { ["id"] = id }, Limit = 1
            }, connection, transaction, true).ConfigureAwait(false);
            Ensure(result); return result.Data.SingleOrDefault();
        }
        public async Task<long> Insert<T>(string table, T row) where T : class
        {
            var values = typeof(T).GetProperties().Where(p => p.Name != "Id")
                .ToDictionary(p => Column(p.Name), p => p.GetValue(row)!, StringComparer.Ordinal);
            if (values.ContainsKey("scope_key") && !Equals(values["scope_key"], scope.ScopeKey))
                throw new StorageProcessingException("STORAGE_PROCESSING_SCOPE_MISMATCH");
            var result = await writes.InsertLongBeginTransV2Async(new QueryOptions {
                TableName = Table(table), DefaultAlias = scope.Alias, IdentityColumn = "id",
                ReglasValidacionCampo = values,
                CampoParameterRegla = values.Keys.Select(name => new CampoParameterRegla { Nombre = name, CampoTipo = new CampoTipo { Tipo = "object" } }).ToList()
            }, connection, transaction, token).ConfigureAwait(false);
            Ensure(result); return result.Data.Single();
        }
        public async Task<bool> Update(string table, Dictionary<string, object> filters, Dictionary<string, object?> changes, bool scoped = true)
        {
            if (scoped) filters["scope_key"] = scope.ScopeKey;
            var result = await writes.UpdateExactBeginTransV2Async(new QueryOptions {
                TableName = Table(table), DefaultAlias = scope.Alias, Filters = filters, UpdateValues = changes
            }, connection, transaction, token).ConfigureAwait(false);
            Ensure(result); return result.TotalRecords == 1;
        }
        private static void Ensure<T>(QueryResult<T> result)
        {
            if (!result.Success) throw new StorageProcessingException(
                result.ErrorKind == DatabaseErrorKind.DuplicateKey ? "STORAGE_PROCESSING_DUPLICATE" : "STORAGE_PROCESSING_DATABASE_FAILED", result.Cause);
        }
    }
}
