using Dapper;
using MySql.Data.MySqlClient;
using System.Data.Common;
using System.Text.RegularExpressions;

namespace MiApp.Repository.DataAccess;

public partial class DapperCrudEngine
{
    /// <summary>Inserts a parent and related child on one connection, or rolls back both.
    /// Requires MySQL InnoDB and a full, single-column unique key on the child.</summary>
    public async Task<QueryResult<int>> InsertRelatedAtomicAsync(QueryOptions parent, QueryOptions child,
        string parentKey, string childForeignKey, string uniqueColumn, CancellationToken cancellationToken = default)
    {
        static QueryResult<int> Fail(int code) => new()
        {
            ErrorCode = code, Success = false,
            Message = code == 409 ? "Registro duplicado" : code == 412
                ? "Se requieren tablas InnoDB y una clave unica completa." : "No fue posible completar la transaccion."
        };
        var insertingChild = false;
        try
        {
            cancellationToken.ThrowIfCancellationRequested();
            if (DBconexion.ProviderBsd() != "mysql" || string.IsNullOrWhiteSpace(parent.DefaultAlias)
                || parent.DefaultAlias != child.DefaultAlias) return Fail(412);
            static string Identifier(string value) => Regex.IsMatch(value, @"\A[A-Za-z_][A-Za-z0-9_]*\z")
                ? "`" + value + "`" : throw new ArgumentException("Invalid identifier.");
            var parentTable = Identifier(parent.TableName);
            var childTable = Identifier(child.TableName);
            Identifier(parentKey);
            Identifier(childForeignKey);
            Identifier(uniqueColumn);
            if (parent.ReglasValidacionCampo.Count == 0 || child.ReglasValidacionCampo.Count == 0)
                return Fail(400);

            using var connection = await DBconexion.GetOpenConnectionAsync(parent.DefaultAlias);
            if (connection is not DbConnection db) return Fail(412);
            const string schemaSql = """
                SELECT COUNT(*) FROM information_schema.TABLES
                WHERE TABLE_SCHEMA = DATABASE() AND TABLE_NAME IN (@Parent, @Child) AND ENGINE = 'InnoDB'
                """;
            var tables = await db.ExecuteScalarAsync<int>(new CommandDefinition(schemaSql,
                new { Parent = parent.TableName, Child = child.TableName }, cancellationToken: cancellationToken));
            const string uniqueSql = """
                SELECT COUNT(*) FROM (
                  SELECT INDEX_NAME FROM information_schema.STATISTICS
                  WHERE TABLE_SCHEMA = DATABASE() AND TABLE_NAME = @Table AND NON_UNIQUE = 0
                  GROUP BY INDEX_NAME
                  HAVING COUNT(*) = 1 AND MAX(COLUMN_NAME) = @Column AND MAX(SUB_PART) IS NULL
                ) AS unique_indexes
                """;
            var indexes = await db.ExecuteScalarAsync<int>(new CommandDefinition(uniqueSql,
                new { Table = child.TableName, Column = uniqueColumn }, cancellationToken: cancellationToken));
            if (tables != 2 || indexes == 0) return Fail(412);

            await using var transaction = await db.BeginTransactionAsync(cancellationToken);
            try
            {
                static string InsertSql(string table, Dictionary<string, object> values) =>
                    $"INSERT INTO {table} ({string.Join(",", values.Keys.Select(Identifier))}) VALUES ({string.Join(",", values.Keys.Select(k => "@" + k))})";
                var id = await db.ExecuteScalarAsync<int>(new CommandDefinition(
                    InsertSql(parentTable, parent.ReglasValidacionCampo) + "; SELECT LAST_INSERT_ID();",
                    parent.ReglasValidacionCampo, transaction, cancellationToken: cancellationToken));
                var childValues = new Dictionary<string, object>(child.ReglasValidacionCampo) { [childForeignKey] = id };
                insertingChild = true;
                await db.ExecuteAsync(new CommandDefinition(InsertSql(childTable, childValues), childValues,
                    transaction, cancellationToken: cancellationToken));
                cancellationToken.ThrowIfCancellationRequested();
                await transaction.CommitAsync(cancellationToken);
                return new QueryResult<int> { Success = true, Data = new[] { id }, TotalRecords = 2, Message = "Registro atomico creado." };
            }
            catch
            {
                await transaction.RollbackAsync(CancellationToken.None);
                throw;
            }
        }
        catch (OperationCanceledException) { throw; }
        catch (MySqlException ex) when (ex.Number == 1062 && insertingChild) { return Fail(409); }
        catch (Exception) { return Fail(500); }
    }
}
