using MiApp.Repository.Repositorio.DataAccess;
using Dapper;
using MySql.Data.MySqlClient;
using System.Data.Common;
using System.Text.RegularExpressions;

namespace MiApp.Repository.DataAccess;

public partial class DapperCrudEngine
{
    public async Task<QueryResult<int>> InsertDispatchWithAttachmentsAtomicAsync(QueryOptions outbox, QueryOptions idempotency,
        QueryOptions initialState, IReadOnlyList<QueryOptions> attachments, CancellationToken cancellationToken = default)
    {
        static QueryResult<int> Fail(int code, Exception? cause = null) => new()
        {
            ErrorCode = code,
            Cause = cause,
            Success = false,
            Message = code == 409 ? "Registro duplicado" : code == 412
                ? "Se requieren tablas InnoDB y una clave unica completa." : "No fue posible completar la transaccion."
        };
        var stage = 0;
        try
        {
            cancellationToken.ThrowIfCancellationRequested();
            if (DBconexion.ProviderBsd() != "mysql" || string.IsNullOrWhiteSpace(outbox.DefaultAlias)
                || outbox.DefaultAlias != idempotency.DefaultAlias || outbox.DefaultAlias != initialState.DefaultAlias)
                return Fail(412);

            static string Identifier(string value) => Regex.IsMatch(value, @"\A[A-Za-z_][A-Za-z0-9_]*\z")
                ? "`" + value + "`" : throw new ArgumentException("Invalid identifier.");
            var outboxTable = Identifier(outbox.TableName);
            var idempotencyTable = Identifier(idempotency.TableName);
            var stateTable = Identifier(initialState.TableName);
            if (outbox.ReglasValidacionCampo.Count == 0 || idempotency.ReglasValidacionCampo.Count == 0
                || initialState.ReglasValidacionCampo.Count == 0)
                return Fail(400);

            using var connection = await DBconexion.GetOpenConnectionAsync(outbox.DefaultAlias);
            if (connection is not DbConnection db) return Fail(412);
            const string schemaSql = """
                SELECT COUNT(*) FROM information_schema.TABLES
                WHERE TABLE_SCHEMA = DATABASE()
                  AND TABLE_NAME IN (@Outbox, @Idempotency, @State)
                  AND ENGINE = 'InnoDB'
                """;
            var tables = await db.ExecuteScalarAsync<int>(new CommandDefinition(schemaSql, new
            {
                Outbox = outbox.TableName,
                Idempotency = idempotency.TableName,
                State = initialState.TableName
            }, cancellationToken: cancellationToken));
            const string uniqueSql = """
                SELECT COUNT(*) FROM (
                  SELECT INDEX_NAME FROM information_schema.STATISTICS
                  WHERE TABLE_SCHEMA = DATABASE() AND TABLE_NAME = @Table AND NON_UNIQUE = 0
                  GROUP BY INDEX_NAME
                  HAVING COUNT(*) = 1 AND MAX(COLUMN_NAME) = 'idempotency_key' AND MAX(SUB_PART) IS NULL
                ) AS unique_indexes
                """;
            var indexes = await db.ExecuteScalarAsync<int>(new CommandDefinition(uniqueSql,
                new { Table = idempotency.TableName }, cancellationToken: cancellationToken));
            if (tables != 3 || indexes == 0) return Fail(412);
            if (attachments.Count > 0)
            {
                if (attachments.Count > 100 || attachments.Any(a => a.TableName != "ra_email_outbox_adjunto"
                    || a.DefaultAlias != outbox.DefaultAlias || a.ReglasValidacionCampo.Count == 0)) return Fail(400);
                var attachmentTableValid = await db.ExecuteScalarAsync<int>(new CommandDefinition(
                    "SELECT COUNT(*) FROM information_schema.TABLES WHERE TABLE_SCHEMA = DATABASE() AND TABLE_NAME = @Table AND ENGINE = 'InnoDB'",
                    new { Table = "ra_email_outbox_adjunto" }, cancellationToken: cancellationToken));
                if (attachmentTableValid != 1) return Fail(412);
            }

            static string InsertSql(string table, Dictionary<string, object> values) =>
                $"INSERT INTO {table} ({string.Join(",", values.Keys.Select(Identifier))}) VALUES ({string.Join(",", values.Keys.Select(k => "@" + k))})";
            await using var transaction = await db.BeginTransactionAsync(cancellationToken);
            try
            {
                stage = 1;
                var id = await db.ExecuteScalarAsync<int>(new CommandDefinition(
                    InsertSql(outboxTable, outbox.ReglasValidacionCampo) + "; SELECT LAST_INSERT_ID();",
                    outbox.ReglasValidacionCampo, transaction, cancellationToken: cancellationToken));
                var idempotencyValues = new Dictionary<string, object>(idempotency.ReglasValidacionCampo)
                {
                    ["id_email_outbox"] = id
                };
                stage = 2;
                await db.ExecuteAsync(new CommandDefinition(InsertSql(idempotencyTable, idempotencyValues),
                    idempotencyValues, transaction, cancellationToken: cancellationToken));
                var stateValues = new Dictionary<string, object>(initialState.ReglasValidacionCampo)
                {
                    ["id_email_outbox"] = id
                };
                stage = 3;
                await db.ExecuteAsync(new CommandDefinition(InsertSql(stateTable, stateValues), stateValues,
                    transaction, cancellationToken: cancellationToken));
                stage = 4;
                foreach (var attachment in attachments)
                {
                    var values = new Dictionary<string, object>(attachment.ReglasValidacionCampo) { ["id_email_outbox"] = id };
                    await db.ExecuteAsync(new CommandDefinition(InsertSql(Identifier(attachment.TableName), values),
                        values, transaction, cancellationToken: cancellationToken));
                }
                cancellationToken.ThrowIfCancellationRequested();
                await transaction.CommitAsync(cancellationToken);
                return new QueryResult<int> { Success = true, Data = new[] { id }, TotalRecords = 3 + attachments.Count, Message = "Despacho atomico creado." };
            }
            catch (Exception primary)
            {
                var diagnostic = new DatabaseOperationDiagnostics();
                diagnostic.Capture(stage == 1 ? "insert-outbox" : stage == 2 ? "insert-reservation" : stage == 3 ? "insert-state" : "insert-attachment", primary);
                try { await transaction.RollbackAsync(CancellationToken.None); }
                catch (Exception secondary) { diagnostic.CaptureSecondary("rollback", secondary); }
                if (primary is OperationCanceledException) throw;
                throw new DatabaseOperationDiagnosticException(diagnostic);
            }
        }
        catch (OperationCanceledException) { throw; }
        catch (DatabaseOperationDiagnosticException exception) { return Fail(exception.Diagnostic.Cause is MySqlException mysql && mysql.Number == 1062 && stage == 2 ? 409 : 500, exception); }
        catch (MySqlException exception) when (exception.Number == 1062 && stage == 2) { return Fail(409, exception); }
        catch (Exception exception) { return Fail(500, exception); }
    }
}
