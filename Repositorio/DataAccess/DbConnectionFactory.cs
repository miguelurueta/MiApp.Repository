using System;
using System.Collections.Generic;
using System.Data;
using System.Data.SqlClient;
using System.Linq;
using System.Threading.Tasks;
using Dapper;

using MySql.Data.MySqlClient;
using Npgsql;
using Microsoft.Data.SqlClient;
using System.Configuration;
using Microsoft.Extensions.Configuration;
namespace MiApp.Repository.Repositorio.DataAccess
{
    public interface IDbConnectionFactory
    {
        IDbConnection GetOpenConnection(string? dbAlias = null);
        Task<IDbConnection> GetOpenConnectionAsync(string? dbAlias = null);
        string ProviderBsd();
        IEnumerable<string> GetAvailableAliases();
    }

    /// <summary>
    /// Fábrica de conexiones multiplex con detección dinámica de alias desde el archivo de configuración.
    /// Soporta MySQL, PostgreSQL y SQL Server con conexión síncrona y asíncrona.
    /// </summary>
    /// 
    public class DbConnectionFactoryImpl : IDbConnectionFactory
    {
        private readonly string dbEngine;
        private readonly string defaultAlias;
        private readonly Dictionary<string, string> connectionMap;
        private readonly IConfiguration _configuration;

        public DbConnectionFactoryImpl(IConfiguration configuration, string defaultDbAlias = "DA")
        {
            _configuration = configuration;
            dbEngine = _configuration["DbEngine"]
                ?? throw new Exception("No se ha configurado DbEngine en appsettings.");
            defaultAlias = defaultDbAlias;
            connectionMap = LoadConnectionMap();
        }

        private Dictionary<string, string> LoadConnectionMap()
        {
            var map = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);

            foreach (var cs in _configuration.GetSection("ConnectionStrings").GetChildren())
            {
                var name = cs.Key.ToLower();

                if (dbEngine == "mysql" && name.StartsWith("mysqlconnection_"))
                    map[name.Replace("mysqlconnection_", "")] = cs.Key;

                else if (dbEngine == "postgresql" && name.StartsWith("postgresconnection_"))
                    map[name.Replace("postgresconnection_", "")] = cs.Key;

                else if (dbEngine == "sqlserver" && name.StartsWith("sqlserverconnection_"))
                    map[name.Replace("sqlserverconnection_", "")] = cs.Key;
            }

            if (map.Count == 0)
                throw new Exception($"No hay ConnectionStrings para {dbEngine}");

            return map;
        }

        public IDbConnection GetOpenConnection(string? dbAlias = null)
        {
            var conn = CreateConnection(NormalizeAlias(dbAlias));
            conn.Open();
            return conn;
        }

        public async Task<IDbConnection> GetOpenConnectionAsync(string? dbAlias = null)
        {
            var conn = CreateConnection(NormalizeAlias(dbAlias));

            if (conn is MySqlConnection my) await my.OpenAsync();
            else if (conn is NpgsqlConnection pg) await pg.OpenAsync();
            else if (conn is SqlConnection sql) await sql.OpenAsync();
            else throw new NotSupportedException("Proveedor desconocido");
            return conn;
        }

        private string NormalizeAlias(string? alias)
            => string.IsNullOrWhiteSpace(alias) ? defaultAlias : alias.Trim().ToLower();

        private IDbConnection CreateConnection(string alias)
        {
            if (!connectionMap.TryGetValue(alias, out var name))
                throw new Exception($"Alias no existe: {alias}");

            var cs = _configuration.GetConnectionString(name);

            return dbEngine switch
            {
                "mysql" => new MySqlConnection(cs),
                "postgresql" => new NpgsqlConnection(cs),
                "sqlserver" => new SqlConnection(cs),
                _ => throw new NotSupportedException($"Motor no soportado: {dbEngine}")
            };
        }

        public string ProviderBsd() => dbEngine;
        public IEnumerable<string> GetAvailableAliases() => connectionMap.Keys;
    }


    
}
