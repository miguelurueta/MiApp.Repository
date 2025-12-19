using System;
using System.Collections.Generic;
using System.Data;
using System.Data.SqlClient;
using System.Linq;
using System.Threading.Tasks;
using Dapper;
using Microsoft.Extensions.Configuration;
using MySql.Data.MySqlClient;
using Npgsql;
using Microsoft.Data.SqlClient;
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
    public class DbConnectionFactoryImpl : IDbConnectionFactory
    {
        private readonly string dbEngine;
        private readonly string defaultAlias;
        private readonly Dictionary<string, string> connectionMap;
        private readonly IConfiguration _configuration;

        // Constructor donde inyectamos IConfiguration
        public DbConnectionFactoryImpl(IConfiguration configuration, string defaultDbAlias = "DA")
        {
            _configuration = configuration;
#pragma warning disable CS8601 // Posible asignación de referencia nula
            dbEngine = _configuration["DbEngine"]; // Se obtiene el motor de base de datos desde la configuración
#pragma warning restore CS8601 // Posible asignación de referencia nula
            defaultAlias = defaultDbAlias;
            connectionMap = LoadConnectionMap(); // Carga los alias de las conexiones desde la configuración

            // Reemplaza esta línea:
            // using System.Data.SqlClient;

            // Por esta línea:
            
            if (string.IsNullOrEmpty(dbEngine))
            {
                throw new Exception("No se ha configurado el valor de 'DbEngine' en AppSettings.");
            }
        }

        // Carga los alias de las cadenas de conexión desde la configuración
        private Dictionary<string, string> LoadConnectionMap()
        {
            var map = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
            var connectionStrings = _configuration.GetSection("ConnectionStrings").GetChildren();

            foreach (var cs in connectionStrings)
            {
                if (cs == null || string.IsNullOrEmpty(cs.Key)) continue;

                var name = cs.Key.ToLower();
                if (name.Contains("mysqlconnection_") && dbEngine.ToLower() == "mysql")
                {
                    var aliasName = name.Replace("mysqlconnection_", "");
                    map[aliasName] = cs.Key;
                }
                else if (name.Contains("postgresconnection_") && dbEngine.ToLower() == "postgresql")
                {
                    var aliasName = name.Replace("postgresconnection_", "");
                    map[aliasName] = cs.Key;
                }
                else if (name.Contains("sqlserverconnection_") && dbEngine.ToLower() == "sqlserver")
                {
                    var aliasName = name.Replace("sqlserverconnection_", "");
                    map[aliasName] = cs.Key;
                }
                else if (name == "sqlserverconnection" && dbEngine.ToLower() == "sqlserver")
                {
                    map["default"] = cs.Key;
                }
            }

            if (map.Count == 0)
            {
                throw new Exception($"No se encontraron cadenas de conexión para el motor '{dbEngine}'.");
            }

            return map;
        }

        // Reemplaza la firma del método para que el parámetro acepte nulos (string?)
        // Esto corrige ambos errores CS8767 y CS8625.
        public IDbConnection GetOpenConnection(string? dbAlias = null)
        {
            var aliasFinal = string.IsNullOrWhiteSpace(dbAlias) ? defaultAlias : dbAlias.ToLower();
            var conn = CreateConnection(aliasFinal);
            conn.Open();
            return conn;
        }
        public async Task<IDbConnection> GetOpenConnectionAsync(string? dbAlias = null)
        {
            // 🔥 Corrección crítica: normalizar alias
            var aliasFinal = string.IsNullOrWhiteSpace(dbAlias)
                ? defaultAlias
                : dbAlias.Trim().ToLower();

            var conn = CreateConnection(aliasFinal);

            try
            {
                switch (dbEngine.ToLower())
                {
                    case "mysql":
                        await ((MySqlConnection)conn).OpenAsync();
                        break;
                    case "postgresql":
                        await ((NpgsqlConnection)conn).OpenAsync();
                        break;
                    case "sqlserver":
                        await ((SqlConnection)conn).OpenAsync();
                        break;
                    default:
                        throw new NotSupportedException($"Motor no soportado: {dbEngine}");
                }
               
                return conn;
            }
            catch (Exception ex)
            {
                throw new ApplicationException(
                    $"Error al abrir conexión asíncrona ({aliasFinal}) para motor '{dbEngine}': {ex.Message}",
                    ex
                );
            }
        }

       

        // Método para crear la conexión según el alias proporcionado
        private IDbConnection CreateConnection(string aliasFinal)
        {
            if (!connectionMap.ContainsKey(aliasFinal))
            {
                if (connectionMap.ContainsKey("default"))
                {
                    aliasFinal = "default";
                }
                else
                {
                    throw new ArgumentException($"Alias de conexión desconocido: {aliasFinal}");
                }
            }

            var connectionName = connectionMap[aliasFinal];
            var connectionString = _configuration.GetConnectionString(connectionName); // Usamos IConfiguration para obtener la cadena de conexión

            switch (dbEngine.ToLower())
            {
                case "mysql":
                    return new MySqlConnection(connectionString);
                case "postgresql":
                    return new NpgsqlConnection(connectionString);
                case "sqlserver":
                    return new SqlConnection(connectionString);
                default:
                    throw new NotSupportedException($"Motor de base de datos no soportado: {dbEngine}");
            }
           

        }

        // Método para obtener el nombre del proveedor activo
        public string ProviderBsd()
        {
            return dbEngine;
        }

        // Método para obtener todos los alias disponibles
        public IEnumerable<string> GetAvailableAliases()
        {
            return connectionMap.Keys;
        }
    }
}
