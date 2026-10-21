using System.Data;
using System.Text.RegularExpressions;
using Dapper;
using MiApp.Models.Models.Radicacion.Terminar;

namespace MiApp.Repository.Repositorio.Radicacion.Terminar;

public sealed class CloseRadicationTopologyGate
{
    internal const string State = "ra_rad_estados_modulo_radicacion";
    internal const string Intent = "ra_cierre_radicacion_idempotencia";
    internal const string Audit = "ra_cierre_radicacion_auditoria";
    internal static readonly string[] Tables = [State, Intent, Audit, "remit_dest_interno", "tipo_doc_entrante"];

    public async Task VerifyAsync(IDbConnection connection, IDbTransaction transaction, CancellationToken ct)
    {
        var engines = (await connection.QueryAsync<TableRow>(new CommandDefinition(
            "SELECT TABLE_NAME Name, ENGINE Engine FROM information_schema.TABLES WHERE TABLE_SCHEMA=DATABASE() AND TABLE_NAME IN @Tables",
            new { Tables }, transaction, cancellationToken: ct))).ToArray();
        Require(engines.Length == Tables.Length && engines.All(x => x.Engine == "InnoDB"), "NON_TRANSACTIONAL_TABLE");
        var columns = (await connection.QueryAsync<ColumnRow>(new CommandDefinition("""
            SELECT TABLE_NAME TableName,COLUMN_NAME Name,COLUMN_TYPE Type,IS_NULLABLE Nullable,EXTRA Extra
            FROM information_schema.COLUMNS WHERE TABLE_SCHEMA=DATABASE() AND TABLE_NAME IN @Tables
            """, new { Tables = new[] { Intent, Audit } }, transaction, cancellationToken: ct))).ToArray();
        VerifyColumns(columns, Intent, "id_cierre_idempotencia:bigint,id_estado_radicado:bigint,id_usuario_gestion:int,operacion:varchar(32),client_request_id:varchar(128),payload_hash:char(64),estado:varchar(16),codigo_resultado:varchar(128)?,resultado_canonico:longtext?,id_cierre_auditoria:bigint?,fecha_creacion:datetime,fecha_actualizacion:datetime", "id_cierre_idempotencia");
        VerifyColumns(columns, Audit, "id_cierre_auditoria:bigint,id_cierre_idempotencia:bigint,id_estado_radicado:bigint,estado_anterior:int,estado_nuevo:int,id_usuario_gestion:int,id_usuario_radicacion:int,operacion:varchar(32),policy_version:varchar(64),request_id:varchar(128),client_request_id:varchar(128),payload_hash:char(64),codigo_resultado:varchar(128),ip_transaccion:varchar(64),fecha_evento_utc:datetime", "id_cierre_auditoria");
        var indexes = (await connection.QueryAsync<IndexRow>(new CommandDefinition("""
            SELECT TABLE_NAME TableName,INDEX_NAME Name,NON_UNIQUE NonUnique,SEQ_IN_INDEX Position,
                COLUMN_NAME ColumnName,SUB_PART PrefixLength FROM information_schema.STATISTICS
            WHERE TABLE_SCHEMA=DATABASE() AND TABLE_NAME IN @Tables
            """, new { Tables }, transaction, cancellationToken: ct))).ToArray();
        VerifyIndex(indexes, Intent, "PRIMARY", true, "id_cierre_idempotencia");
        VerifyIndex(indexes, Audit, "PRIMARY", true, "id_cierre_auditoria");
        VerifyIndex(indexes, State, "PRIMARY", true, "id_estado_radicado");
        VerifyIndex(indexes, "remit_dest_interno", "PRIMARY", true, "id_Remit_Dest_Int");
        VerifyIndex(indexes, "tipo_doc_entrante", "PRIMARY", true, "id_Tipo_Doc_Entrante");
        VerifyIndex(indexes, Intent, "UX_ra_cierre_idem_intencion", true, "id_estado_radicado", "id_usuario_gestion", "operacion", "client_request_id");
        VerifyIndex(indexes, Intent, "IX_ra_cierre_idem_auditoria", false, "id_cierre_auditoria");
        VerifyIndex(indexes, Audit, "UX_ra_cierre_audit_idempotencia", true, "id_cierre_idempotencia");
        VerifyIndex(indexes, Audit, "IX_ra_cierre_audit_radicado_fecha", false, "id_estado_radicado", "fecha_evento_utc");
        VerifyIndex(indexes, Audit, "IX_ra_cierre_audit_usuario_fecha", false, "id_usuario_gestion", "fecha_evento_utc");
        var fk = await connection.ExecuteScalarAsync<int>(new CommandDefinition("""
            SELECT COUNT(*) FROM information_schema.KEY_COLUMN_USAGE WHERE TABLE_SCHEMA=DATABASE()
              AND TABLE_NAME=@Audit AND COLUMN_NAME='id_cierre_idempotencia'
              AND REFERENCED_TABLE_SCHEMA=DATABASE() AND REFERENCED_TABLE_NAME=@Intent
              AND REFERENCED_COLUMN_NAME='id_cierre_idempotencia'
            """, new { Audit, Intent }, transaction, cancellationToken: ct));
        Require(fk == 1, "AUDIT_FOREIGN_KEY_UNAVAILABLE");
        // MySQL 5.1 effective account metadata, including database/global grants.
        const string grantee = "CONCAT(CHAR(39),REPLACE(SUBSTRING_INDEX(CURRENT_USER(),'@',1),CHAR(39),CONCAT(CHAR(39),CHAR(39))),CHAR(39),'@',CHAR(39),REPLACE(SUBSTRING_INDEX(CURRENT_USER(),'@',-1),CHAR(39),CONCAT(CHAR(39),CHAR(39))),CHAR(39))";
        var grants = (await connection.QueryAsync<GrantRow>(new CommandDefinition(
            $"SELECT TABLE_NAME TableName,PRIVILEGE_TYPE Privilege FROM information_schema.TABLE_PRIVILEGES WHERE TABLE_SCHEMA=DATABASE() AND GRANTEE={grantee} " +
            $"UNION ALL SELECT '*' TableName,PRIVILEGE_TYPE Privilege FROM information_schema.SCHEMA_PRIVILEGES WHERE TABLE_SCHEMA=DATABASE() AND GRANTEE={grantee} " +
            $"UNION ALL SELECT '*' TableName,PRIVILEGE_TYPE Privilege FROM information_schema.USER_PRIVILEGES WHERE GRANTEE={grantee}",
            transaction: transaction, cancellationToken: ct))).ToArray();
        bool Has(string table, string privilege) => grants.Any(g => (g.TableName == "*" || g.TableName == table) && g.Privilege == privilege);
        Require(Tables.All(t => Has(t, "SELECT")) && Has(State, "UPDATE") && Has(Intent, "INSERT")
            && Has(Intent, "UPDATE") && Has(Audit, "INSERT"), "EFFECTIVE_PRIVILEGES_UNAVAILABLE");
    }

    private static void VerifyColumns(ColumnRow[] all, string table, string spec, string identity)
    {
        var expected = spec.Split(','); var actual = all.Where(x => x.TableName == table).ToArray();
        Require(actual.Length == expected.Length, "SCHEMA_COLUMNS_MISMATCH");
        foreach (var field in expected)
        {
            var parts = field.Split(':'); var nullable = parts[1].EndsWith('?');
            var row = actual.SingleOrDefault(x => x.Name == parts[0]);
            Require(row != null && Regex.Replace(row.Type.ToLowerInvariant(), @"\b(bigint|int)\(\d+\)", "$1") == parts[1].TrimEnd('?')
                && row.Nullable == (nullable ? "YES" : "NO")
                && (row.Extra.Contains("auto_increment", StringComparison.OrdinalIgnoreCase) == (row.Name == identity)), "SCHEMA_COLUMN_MISMATCH");
        }
    }
    private static void VerifyIndex(IndexRow[] all, string table, string name, bool unique, params string[] columns)
    {
        var rows = all.Where(x => x.TableName == table && x.Name == name).OrderBy(x => x.Position).ToArray();
        Require(rows.Select(x => x.ColumnName).SequenceEqual(columns, StringComparer.OrdinalIgnoreCase)
            && rows.All(x => x.NonUnique == (unique ? 0 : 1) && x.PrefixLength == null), "SCHEMA_INDEX_MISMATCH");
    }
    private static void Require(bool condition, string code)
    { if (!condition) throw new CloseRadicationException(CloseRadicationFailureKind.AtomicityUnavailable, "topology", code); }
    private sealed class TableRow { public string Name { get; set; } = ""; public string Engine { get; set; } = ""; }
    private sealed class ColumnRow { public string TableName { get; set; } = ""; public string Name { get; set; } = ""; public string Type { get; set; } = ""; public string Nullable { get; set; } = ""; public string Extra { get; set; } = ""; }
    private sealed class IndexRow { public string TableName { get; set; } = ""; public string Name { get; set; } = ""; public int NonUnique { get; set; } public int Position { get; set; } public string ColumnName { get; set; } = ""; public int? PrefixLength { get; set; } }
    private sealed class GrantRow { public string TableName { get; set; } = ""; public string Privilege { get; set; } = ""; }
}
