using Dapper;
using MiApp.Models.Models.Workflow.Usuario;
using MiApp.Repository.ErrorController;
using MiApp.Repository.Repositorio.DataAccess;
using System.Collections;
using System.Collections.Generic;
using System.ComponentModel.DataAnnotations;
using System.Data;
using System.Diagnostics;
using System.Reflection;
using System.Text.RegularExpressions;
using System.Threading.Tasks;
namespace MiApp.Repository.DataAccess
{
    public interface IDapperCrudEngine {
        Task<QueryResult<int>> InsertRelatedAtomicAsync(QueryOptions parent, QueryOptions child, string parentKey, string childForeignKey, string uniqueColumn, CancellationToken cancellationToken = default) =>
            throw new NotSupportedException("Atomic related inserts are not supported by this test double.");
        Task<QueryResult<int>> InsertBeginTrandAsync<T>(QueryOptions _Option,T entity,string Usuario,IDbConnection conn,IDbTransaction trans,bool returnKey = true,string keyName = "");
        Task<QueryResult<T>> GetAllAsync<T>(QueryOptions _Option) where T : class;
        Task<QueryResult<T>> GetAllBeginTransAsync<T>(QueryOptions _Option,IDbConnection conn,IDbTransaction trans,bool OptionForUpdate);
        Task<QueryResult<bool>> UpdateBeginTransAsync(QueryOptions _Option, IDbConnection conn, IDbTransaction trans, string Usuario);
        Task<QueryResult<int>> InsertAsync<T>(QueryOptions _Option, T entity, string Usuario, bool returnKey = true);
        Task<QueryResult<int>> InsertDynamicWithValidationAsync(QueryOptions _Option, string Usuario, bool returnKey = false, string keyName = "");
        Task<QueryResult<bool>> UpdateAsync<T>(QueryOptions _Option, T entity, string Usuario);
        Task<QueryResult<bool>> UpdateDynamicWithValidationAsync(QueryOptions _Option, string Usuario);
        Task<QueryResult<bool>> DeleteBeginTransAsync<T>(QueryOptions _Option, IDbConnection conn, IDbTransaction trans);
        Task<QueryResult<bool>> DeleteAsync<T>(QueryOptions _Option);
        QueryOptions CreateQuery();
       
    }
    public interface IDapperCrudDispatchTransactionEngine
    {
        Task<QueryResult<int>> InsertDispatchWithAttachmentsAtomicAsync(QueryOptions outbox, QueryOptions idempotency,
            QueryOptions initialState, IReadOnlyList<QueryOptions> attachments, CancellationToken cancellationToken = default)
            => throw new NotSupportedException("Attachment transaction not supported.");
        Task<QueryResult<int>> InsertDispatchAtomicAsync(QueryOptions outbox, QueryOptions idempotency,
            QueryOptions initialState, CancellationToken cancellationToken = default);
    }
    public interface IDapperCrudTransactionalEngine
    {
        Task<QueryResult<long>> InsertLongBeginTransV2Async(QueryOptions option, IDbConnection connection, IDbTransaction transaction, CancellationToken cancellationToken);
        Task<QueryResult<int>> InsertExactBeginTransV2Async(QueryOptions option, IDbConnection connection, IDbTransaction transaction, CancellationToken cancellationToken);
        Task<QueryResult<bool>> UpdateExactBeginTransV2Async(QueryOptions option, IDbConnection connection, IDbTransaction transaction, CancellationToken cancellationToken);
    }

    public partial class DapperCrudEngine : IDapperCrudEngine, IDapperCrudTransactionalEngine, IDapperCrudDispatchTransactionEngine
    {
        public IDbConnectionFactory DBconexion { get; set; }
        public QueryOptions _QueryOptions { get; set; } = new QueryOptions();

        // Constructor
        public DapperCrudEngine(IDbConnectionFactory _DB)
        {
            DBconexion = _DB;
        }

        public Task<QueryResult<long>> InsertLongBeginTransV2Async(
            QueryOptions option, IDbConnection connection, IDbTransaction transaction,
            CancellationToken cancellationToken) =>
            InsertTransactionalV2Async(option, connection, transaction, returnIdentity: true, cancellationToken);

        public async Task<QueryResult<int>> InsertExactBeginTransV2Async(
            QueryOptions option, IDbConnection connection, IDbTransaction transaction,
            CancellationToken cancellationToken)
        {
            var result = new QueryResult<int>();
            try
            {
                var (sql, parameters, _) = BuildInsertV2(option, connection, returnIdentity: false);
                ValidateTransaction(connection, transaction);
                var rows = await connection.ExecuteAsync(new CommandDefinition(sql, parameters, transaction, cancellationToken: cancellationToken));
                SetSuccess(result, rows, new[] { rows });
            }
            catch (OperationCanceledException) { throw; }
            catch (Exception ex) { SetFailure(result, ex); }
            return result;
        }

        public async Task<QueryResult<bool>> UpdateExactBeginTransV2Async(
            QueryOptions option, IDbConnection connection, IDbTransaction transaction,
            CancellationToken cancellationToken)
        {
            var result = new QueryResult<bool>();
            try
            {
                ValidateTransaction(connection, transaction);
                if (option.UpdateValues.Count == 0) throw new ArgumentException("UpdateValues es obligatorio.");
                if (option.Filters.Count == 0 && option.NullFilters.Count == 0 && option.NotNullFilters.Count == 0)
                    throw new ArgumentException("Se requiere al menos un filtro.");
                var provider = ResolveProvider(connection);
                var parameters = new DynamicParameters();
                var set = string.Join(",", option.UpdateValues.Select(value =>
                {
                    parameters.Add($"upd_{value.Key}", value.Value);
                    return $"{QuoteStrict(value.Key, provider)}=@upd_{value.Key}";
                }));
                var predicates = option.Filters.Select(filter =>
                {
                    parameters.Add($"f_{filter.Key}", filter.Value);
                    return $"{QuoteStrict(filter.Key, provider)}=@f_{filter.Key}";
                }).Concat(option.NullFilters.Select(column => $"{QuoteStrict(column, provider)} IS NULL"))
                  .Concat(option.NotNullFilters.Select(column => $"{QuoteStrict(column, provider)} IS NOT NULL"));
                var sql = $"UPDATE {QuoteStrict(option.TableName, provider)} SET {set} WHERE {string.Join(" AND ", predicates)}";
                var rows = await connection.ExecuteAsync(new CommandDefinition(sql, parameters, transaction, cancellationToken: cancellationToken));
                SetSuccess(result, rows, new[] { rows > 0 });
            }
            catch (OperationCanceledException) { throw; }
            catch (Exception ex) { SetFailure(result, ex); }
            return result;
        }

        private async Task<QueryResult<long>> InsertTransactionalV2Async(
            QueryOptions option, IDbConnection connection, IDbTransaction transaction,
            bool returnIdentity, CancellationToken cancellationToken)
        {
            var result = new QueryResult<long>();
            try
            {
                ValidateTransaction(connection, transaction);
                var (sql, parameters, provider) = BuildInsertV2(option, connection, returnIdentity);
                var identitySql = provider switch
                {
                    "mysql" or "mariadb" => "; SELECT LAST_INSERT_ID();",
                    "sqlserver" => "; SELECT CAST(SCOPE_IDENTITY() AS BIGINT);",
                    "postgresql" => $" RETURNING {QuoteStrict(option.IdentityColumn, provider)};",
                    _ => throw new NotSupportedException($"Proveedor no soportado: {provider}")
                };
                var id = await connection.ExecuteScalarAsync<long>(new CommandDefinition(sql + identitySql, parameters, transaction, cancellationToken: cancellationToken));
                SetSuccess(result, id > 0 ? 1 : 0, new[] { id });
            }
            catch (OperationCanceledException) { throw; }
            catch (Exception ex) { SetFailure(result, ex); }
            return result;
        }

        private (string Sql, DynamicParameters Parameters, string Provider) BuildInsertV2(
            QueryOptions option, IDbConnection connection, bool returnIdentity)
        {
            if (option.CampoParameterRegla.Count == 0 || option.ReglasValidacionCampo.Count == 0)
                throw new ArgumentException("Campos y valores son obligatorios.");
            if (returnIdentity && string.IsNullOrWhiteSpace(option.IdentityColumn))
                throw new ArgumentException("IdentityColumn es obligatorio.");
            var provider = ResolveProvider(connection);
            var columns = string.Join(",", option.CampoParameterRegla.Select(field => QuoteStrict(field.Nombre, provider)));
            var values = string.Join(",", option.CampoParameterRegla.Select(field => "@" + field.Nombre));
            return ($"INSERT INTO {QuoteStrict(option.TableName, provider)} ({columns}) VALUES ({values})",
                new DynamicParameters(option.ReglasValidacionCampo), provider);
        }

        private string ResolveProvider(IDbConnection connection)
        {
            var configured = DBconexion.ProviderBsd().Trim().ToLowerInvariant();
            var actual = connection.GetType().FullName switch
            {
                "MySql.Data.MySqlClient.MySqlConnection" => "mysql",
                "Microsoft.Data.SqlClient.SqlConnection" => "sqlserver",
                "Npgsql.NpgsqlConnection" => "postgresql",
                _ => configured
            };
            if (configured == "mariadb" && actual == "mysql") actual = "mariadb";
            if (!string.Equals(configured, actual, StringComparison.OrdinalIgnoreCase))
                throw new InvalidOperationException("La conexión no corresponde al proveedor configurado.");
            return configured;
        }

        private static void ValidateTransaction(IDbConnection connection, IDbTransaction transaction)
        {
            if (connection.State != ConnectionState.Open) throw new InvalidOperationException("La conexión debe estar abierta.");
            if (transaction.Connection is not null && !ReferenceEquals(transaction.Connection, connection))
                throw new InvalidOperationException("La transacción no pertenece a la conexión recibida.");
        }

        private static string QuoteStrict(string identifier, string provider)
        {
            if (string.IsNullOrWhiteSpace(identifier) || !Regex.IsMatch(identifier, @"^[A-Za-z_][A-Za-z0-9_]*(\.[A-Za-z_][A-Za-z0-9_]*)*$"))
                throw new ArgumentException("Identificador SQL inválido.", nameof(identifier));
            return string.Join(".", identifier.Split('.').Select(part => provider switch
            {
                "mysql" or "mariadb" => $"`{part}`",
                "sqlserver" => $"[{part}]",
                "postgresql" => $"\"{part}\"",
                _ => throw new NotSupportedException($"Proveedor no soportado: {provider}")
            }));
        }

        private static void SetSuccess<T>(QueryResult<T> result, int rows, IEnumerable<T> data)
        {
            result.Data = data; result.TotalRecords = rows; result.Success = true;
            result.ErrorCode = 0; result.ErrorKind = DatabaseErrorKind.None;
            result.Message = result.ErrorMessage = "YES";
        }

        private static void SetFailure<T>(QueryResult<T> result, Exception exception)
        {
            result.Cause = exception; // Internal only; preserve the provider cause for typed command handling.
            result.Data = Enumerable.Empty<T>(); result.TotalRecords = 0; result.Success = false;
            result.ErrorCode = 500; result.ErrorKind = Classify(exception);
            result.Message = result.ErrorMessage = "La operación transaccional no pudo completarse.";
        }

        private static DatabaseErrorKind Classify(Exception exception)
        {
            var number = exception.GetType().GetProperty("Number")?.GetValue(exception);
            return number is int value && value is 1062 or 2601 or 2627
                ? DatabaseErrorKind.DuplicateKey : DatabaseErrorKind.Unexpected;
        }
        
        public async Task<QueryResult<T>> GetAllAsync<T>(QueryOptions _Option) where T : class
        {
            var ProviderBD = DBconexion.ProviderBsd();
            // Reemplaza la declaración original:
            // IDbConnection conn = null;

            // Por esta declaración inicializada con el operador null-forgiving:
            IDbConnection? conn = null;
            var result = new QueryResult<T>();
            var RetBuild = new RetBuild { Sql = string.Empty, ErrorCodes = string.Empty };
            // Reemplaza la línea:
            // DynamicParameters dynamicParams = null;
            // Por la siguiente línea para evitar CS8600:
            DynamicParameters dynamicParams = new DynamicParameters();
            var stopwatch = Stopwatch.StartNew();

            try
            {
               
                conn = await DBconexion.GetOpenConnectionAsync(_Option.DefaultAlias);
                if (_Option.MapColumnAttributes)
                    _Option.RawSelect = string.Join(", ", typeof(T).GetProperties()
                        .Where(p => p.GetCustomAttribute<System.ComponentModel.DataAnnotations.Schema.ColumnAttribute>() is not null)
                        .Select(p => Sanitize(p.GetCustomAttribute<System.ComponentModel.DataAnnotations.Schema.ColumnAttribute>()!.Name) + " AS " + Sanitize(p.Name)));
                RetBuild = BuildSql(_Option, ProviderBD);

                if (RetBuild.ErrorCodes != "YES")
                {
                    result.ErrorMessage = RetBuild.ErrorCodes;
                    result.Message = RetBuild.ErrorCodes;
                    return result;
                }

                dynamicParams = BuildQueryParameters(_Option);

                result.SqlGeneral = ConstruirSqlConParametros(RetBuild.Sql, dynamicParams);
                stopwatch.Start();
                result.Data = [.. await conn.QueryAsync<T>(RetBuild.Sql, dynamicParams)];
                stopwatch.Stop();

                if (_Option.EnableAudit)
                {
                    RegistrarAuditoria(
                        RetBuild.Sql,
                        dynamicParams ?? new DynamicParameters(), // Fix: asegura que nunca sea nulo
                        _Option.TableName,
                        "Miguel",
                        result,
                        true,
                        stopwatch.ElapsedMilliseconds,
                        "GetAllAsync",
                        result.ErrorCode != 0 ? result.ErrorMessage : ""
                    );
                }

                result.TotalRecords = result.Data.Count();
                result.ErrorCode = 0;
                result.ErrorMessage = "YES";
                result.Message = "YES";
                result.Success = true;
                return result;
            }
            catch (Exception ex)
            {
                if (_Option.EnableAudit)
                {
                    RegistrarAuditoria(
                        RetBuild.Sql,
                        dynamicParams ?? new DynamicParameters(), // Fix: asegura que nunca sea nulo
                        _Option.TableName,
                        "Miguel",
                        result,
                        true,
                        stopwatch.ElapsedMilliseconds,
                        "GetAllAsync",
                        result.ErrorCode != 0 ? result.ErrorMessage : ""
                    );
                }

                result.Data = Enumerable.Empty<T>();
                result.TotalRecords = 0;
                result.ErrorCode = 500;
                result.ErrorMessage = "GetAllAsync " + ex.Message;
                result.Message = "GetAllAsync " + ex.Message;
                result.Cause = ex;
                return result;
            }
            finally
            {
                conn?.Dispose();
            }
        }
        /// <summary>Inserta una fila dentro de la transacción recibida y conserva la causa interna si falla el proveedor.</summary>
        /// <param name="_Option">Tabla, columnas y valores de la inserción.</param>
        /// <param name="entity">Entidad de la firma histórica.</param>
        /// <param name="Usuario">Identidad utilizada en la auditoría habilitada.</param>
        /// <param name="conn">Conexión abierta.</param>
        /// <param name="trans">Transacción del llamador.</param>
        /// <param name="returnKey">Indica si se devuelve una clave generada.</param>
        /// <param name="keyName">Columna de identidad cuando corresponde.</param>
        /// <returns>Resultado con la clave generada o el estado de fallo.</returns>
        public async Task<QueryResult<int>> InsertBeginTrandAsync<T>(QueryOptions _Option,
                                                                    T entity,
                                                                    string Usuario,
                                                                    IDbConnection conn,
                                                                    IDbTransaction trans,
                                                                    bool returnKey = true,
                                                                    string keyName = "") 
        {
            var result = new QueryResult<int>();
            var stopwatch = new Stopwatch();
            var _parametros = new DynamicParameters();
            string sql = "";

            try
            {
                if (string.IsNullOrWhiteSpace(_Option.TableName))
                    throw new ArgumentException("TableName es obligatorio");

                if (_Option.CampoParameterRegla == null || _Option.CampoParameterRegla.Count == 0)
                    throw new ArgumentException("Campos requeridos");

                if (_Option.ReglasValidacionCampo == null || _Option.ReglasValidacionCampo.Count == 0)
                    throw new ArgumentException("Valores requeridos");

                var provider = DBconexion.ProviderBsd();
                var columnas = string.Join(",", _Option.CampoParameterRegla.Select(c => Sanitize(c.Nombre)));
                var parametros = string.Join(",", _Option.CampoParameterRegla.Select(c => "@" + c.Nombre));
                sql = $"INSERT INTO {Sanitize(_Option.TableName)} ({columnas}) VALUES ({parametros})";

                if (returnKey && !string.IsNullOrWhiteSpace(keyName))
                {
                    switch (provider.ToString())
                    {
                        case "sqlserver":
                            sql += "; SELECT CAST(SCOPE_IDENTITY() as int);";
                            break;
                        case "mysql":
                            sql += "; SELECT LAST_INSERT_ID();";
                            break;
                        case "postgresql":
                            sql += $" RETURNING {Sanitize(keyName)};";
                            break;
                        default:
                            throw new NotSupportedException($"Proveedor no soportado: {provider}");
                    }
                }

                stopwatch.Start();

                if (returnKey)
                {
                    var insertedId = await conn.ExecuteScalarAsync<int>(sql, _Option.ReglasValidacionCampo, trans);
                    result.Data = new[] { insertedId };
                }
                else
                {
                    await conn.ExecuteAsync(sql, _Option.ReglasValidacionCampo, trans);
                    result.Data = Enumerable.Empty<int>();
                }

                stopwatch.Stop();

                result.TotalRecords = 1;
                result.ErrorCode = 0;
                result.ErrorMessage = "YES";
                result.Message = "YES";
                result.Success = true;

                if (_Option.EnableAudit)
                {
                    RegistrarAuditoria(sql, _parametros, _Option.TableName, Usuario, result, false, stopwatch.ElapsedMilliseconds, "InsertBeginTrandAsync", result.Message);
                }

                return result;
            }
            catch (Exception ex)
            {
                result.Data = Enumerable.Empty<int>();
                result.TotalRecords = 0;
                result.ErrorCode = 500;
                result.Cause = ex;
                result.ErrorMessage = $"InsertBeginTrandAsync error (table={_Option.TableName}): {ex.Message}";
                result.Message = $"InsertBeginTrandAsync error (table={_Option.TableName}): {ex.Message}";
                result.Success = false;

                if (_Option.EnableAudit)
                {
                    RegistrarAuditoria(sql, _parametros, _Option.TableName, Usuario, result, false, stopwatch.ElapsedMilliseconds, "InsertBeginTrandAsync", result.Message);
                }

                return result;
            }
        }



        public async Task<QueryResult<T>> GetAllBeginTransAsync<T>(QueryOptions _Option,
                                                                    IDbConnection conn,
                                                                    IDbTransaction trans,
                                                                    bool OptionForUpdate)
        {
            string ProviderBD = DBconexion.ProviderBsd();
            var result = new QueryResult<T>();
            var dynamicParams = new DynamicParameters();
            var stopwatch = Stopwatch.StartNew();
            var RetBuild = new RetBuild { Sql = string.Empty, ErrorCodes = string.Empty };

            try
            {
                // Construir SQL base
                RetBuild = BuildSql(_Option, ProviderBD);
                if (RetBuild.ErrorCodes != "YES")
                {
                    result.ErrorMessage = RetBuild.ErrorCodes;
                    result.Message = RetBuild.ErrorCodes;
                    return result;
                }

                // Agregar parámetros
                dynamicParams = BuildQueryParameters(_Option);

                // Extender SQL con FOR UPDATE si aplica
                string sqlFinal = RetBuild.Sql;
                if (OptionForUpdate || _Option.LockMode == QueryLockMode.ForUpdate)
                {
                    switch (ProviderBD.ToLower())
                    {
                        case "mysql":
                        case "mariadb":
                        case "postgresql":
                            sqlFinal += " FOR UPDATE";
                            break;
                        case "sqlserver":
                            // Insertar WITH (UPDLOCK) en FROM si posible
                            sqlFinal = InsertSqlServerLockHint(sqlFinal);
                            break;
                    }
                }

                result.SqlGeneral = ConstruirSqlConParametros(sqlFinal, dynamicParams);

                // Ejecutar consulta
                result.Data = await conn.QueryAsync<T>(sqlFinal, dynamicParams, trans);
                stopwatch.Stop();

                // Auditoría
                if (_Option.EnableAudit)
                {
                    RegistrarAuditoria(
                        sqlFinal,
                        dynamicParams,
                        _Option.TableName,
                        "Miguel",
                        result,
                        true,
                        stopwatch.ElapsedMilliseconds,
                        "GetAllBeginTransAsync",
                        result.ErrorCode != 0 ? result.ErrorMessage : ""
                    );
                }

                result.TotalRecords = result.Data.Count();
                result.ErrorCode = 0;
                result.ErrorMessage = "YES";
                result.Message = "YES";
                result.Success = true;
                return result;
            }
            catch (Exception ex)
            {
                if (_Option.EnableAudit)
                {
                    RegistrarAuditoria(
                        RetBuild.Sql,
                        dynamicParams,
                        _Option.TableName,
                        "Miguel",
                        result,
                        false,
                        stopwatch.ElapsedMilliseconds,
                        "GetAllBeginTransAsync",
                        ex.Message
                    );
                }

                result.Data = Enumerable.Empty<T>();
                result.TotalRecords = 0;
                result.ErrorCode = 500;
                result.ErrorMessage = "GetAllBeginTransAsync " + ex.Message;
                result.Message = "GetAllBeginTransAsync " + ex.Message;
                result.Cause = ex;
                return result;
            }
        }



        public async Task<QueryResult<int>> InsertAsync<T>(QueryOptions _Option,T entity,string Usuario,bool returnKey = true)
        {
            var result = new QueryResult<int>();
            IDbConnection? conn = null;
            var stopwatch = new Stopwatch();
            var _parametros = new DynamicParameters();
            string sql = string.Empty;

            try
            {
                if (string.IsNullOrWhiteSpace(_Option.TableName))
                    throw new ArgumentException("TableName es obligatorio");

                if (_Option.UseValidateCampos.HasValue && _Option.UseValidateCampos == true)
                {
                    var errores = ValidarCamposDinamicos(_Option.ReglasValidacionCampo, _Option.CampoParameterRegla);
                    if (errores.Any())
                    {
                        result.ErrorCode = 400;
                        result.ErrorMessage = "Errores de validación";
                        result.Message = "Errores de validación";
                        result.Success = false;
                        result.ValidationErrors = errores;
                        return result;
                    }
                }

                conn = await DBconexion.GetOpenConnectionAsync(_Option.DefaultAlias);
                var provider = DBconexion.ProviderBsd();

                // Detectar propiedad marcada con <Key>
                var tipo = typeof(T);
                var keyProp = tipo.GetProperties()
                                  .FirstOrDefault(p => p.GetCustomAttributes(typeof(KeyAttribute), true).Any());

                if (returnKey && keyProp == null)
                    throw new InvalidOperationException("No se encontró propiedad marcada con <Key> en el modelo.");

                // Construir columnas y valores excluyendo la clave si se va a retornar
                var props = returnKey
                    ? tipo.GetProperties().Where(p => p.Name != keyProp.Name)
                    : tipo.GetProperties();

                string ResolveColumnName(PropertyInfo property) =>
                    _Option.MapColumnAttributes
                        ? property.GetCustomAttribute<System.ComponentModel.DataAnnotations.Schema.ColumnAttribute>()?.Name
                            ?? property.Name
                        : property.Name;

                var columns = string.Join(",", props.Select(p => Sanitize(ResolveColumnName(p))));
                var values = string.Join(",", props.Select(p => "@" + p.Name));

                // Verificación de duplicados
                if (_Option.CampoParameterRegla != null)
                {
                    foreach (var campo in _Option.CampoParameterRegla.Where(c => c.CampoTipo.EsUnico))
                    {
                        var valor = _Option.ReglasValidacionCampo[campo.Nombre];
                        var existeSql = $"SELECT COUNT(*) FROM {Sanitize(_Option.TableName)} WHERE {Sanitize(campo.Nombre)} = @{campo.Nombre}_check";
                        var checkParams = new DynamicParameters();
                        checkParams.Add(campo.Nombre + "_check", valor);
                        var existe = await conn.ExecuteScalarAsync<int>(existeSql, checkParams);
                        if (existe > 0)
                        {
                            result.ErrorCode = 409;
                            result.ErrorMessage = $"Ya existe un registro con el valor '{valor}' en el campo '{campo.Nombre}'";
                            result.Message = $"Ya existe un registro con el valor '{valor}' en el campo '{campo.Nombre}'";
                            result.Success = false;
                            result.ValidationErrors.Add(new ValidationError
                            {
                                Field = campo.Nombre,
                                Message = "Registro duplicado",
                                Type = "Unique",
                                AttemptedValue = valor
                            });
                            return result;
                        }
                    }
                }

                // Construir SQL según proveedor
                sql = $"INSERT INTO {Sanitize(_Option.TableName)} ({columns}) VALUES ({values})";

                if (returnKey)
                {
                    switch (provider.ToString())
                    {
                        case "sqlserver":
                            sql += "; SELECT CAST(SCOPE_IDENTITY() as int);";
                            break;
                        case "mysql":
                            sql += "; SELECT LAST_INSERT_ID();";
                            break;
                        case "postgresql":
                            sql += $" RETURNING {Sanitize(ResolveColumnName(keyProp))};";
                            break;
                        default:
                            throw new NotSupportedException($"Proveedor no soportado: {provider}");
                    }
                }

                _parametros = ConvertirEntidadADynamicParameters(entity);

                // Ejecutar y devolver resultado
                stopwatch.Start();
                if (returnKey)
                {
                    var insertedId = await conn.ExecuteScalarAsync<int>(sql, entity);
                    result.Data = new[] { insertedId };
                }
                else
                {
                    await conn.ExecuteAsync(sql, entity);
                    result.Data = Enumerable.Empty<int>();
                }
                stopwatch.Stop();

                result.TotalRecords = 1;
                result.ErrorCode = 0;
                result.ErrorMessage = "YES";
                result.Message = "YES";
                result.Success = true;

                if (_Option.EnableAudit)
                {
                    RegistrarAuditoria(sql, _parametros, _Option.TableName, Usuario, result, false, stopwatch.ElapsedMilliseconds, "InsertAsync", result.Message);
                }

                return result;
            }
            catch (Exception ex)
            {
                result.Data = Enumerable.Empty<int>();
                result.TotalRecords = 0;
                result.ErrorCode = 500;
                result.ErrorMessage = $"InsertAsync error: {ex.Message}";
                result.Message = $"InsertAsync error: {ex.Message}";
                result.Success = false;

                if (_Option.EnableAudit)
                {
                    RegistrarAuditoria(sql, _parametros, _Option.TableName, Usuario, result, false, stopwatch.ElapsedMilliseconds, "InsertAsync", result.Message);
                }

                return result;
            }
            finally
            {
                conn?.Dispose();
            }
        }
        public async Task<QueryResult<int>> InsertDynamicWithValidationAsync(QueryOptions _Option,string Usuario,bool returnKey = false,string keyName = "")
        {
            var result = new QueryResult<int>();
            IDbConnection? conn = null;
            string sql = "";
            var stopwatch = new Stopwatch();
            var _parametros = new DynamicParameters();

            try
            {
                // Validaciones básicas
                if (string.IsNullOrWhiteSpace(_Option.TableName))
                    throw new ArgumentException("TableName es obligatorio");

                if (_Option.CampoParameterRegla == null || !_Option.CampoParameterRegla.Any())
                    throw new ArgumentException("Campos requeridos");

                if (_Option.ReglasValidacionCampo == null || !_Option.ReglasValidacionCampo.Any())
                    throw new ArgumentException("Valores requeridos");

                // Validación dinámica
                var errores = new List<ValidationError>();
                if (_Option.UseValidateCampos.HasValue && _Option.UseValidateCampos.Value)
                {
                    errores = ValidarCamposDinamicos(_Option.ReglasValidacionCampo, _Option.CampoParameterRegla);
                    if (errores.Any())
                    {
                        result.ErrorCode = 400;
                        result.ErrorMessage = "Errores de validación";
                        result.Message = "Errores de validación";
                        result.Success = false;
                        result.ValidationErrors = errores;
                        return result;
                    }
                }

                // Abrir conexión
                conn = await DBconexion.GetOpenConnectionAsync(_Option.DefaultAlias);
                var provider = DBconexion.ProviderBsd();

                var columnas = string.Join(",", _Option.CampoParameterRegla.Select(c => Sanitize(c.Nombre)));
                var parametros = string.Join(",", _Option.CampoParameterRegla.Select(c => "@" + c.Nombre));
                sql = $"INSERT INTO {Sanitize(_Option.TableName)} ({columnas}) VALUES ({parametros})";

                if (returnKey && !string.IsNullOrWhiteSpace(keyName))
                {
                    switch (provider.ToString())
                    {
                        case "sqlserver":
                            sql += "; SELECT CAST(SCOPE_IDENTITY() as int);";
                            break;
                        case "mysql":
                            sql += "; SELECT LAST_INSERT_ID();";
                            break;
                        case "postgresql":
                            sql += $" RETURNING {Sanitize(keyName)};";
                            break;
                        default:
                            throw new NotSupportedException($"Proveedor no soportado: {provider}");
                    }
                }

                _parametros = new DynamicParameters();
                foreach (var kvp in _Option.ReglasValidacionCampo)
                {
                    _parametros.Add(kvp.Key, kvp.Value);
                }

                // Verificación de duplicados
                foreach (var campo in _Option.CampoParameterRegla.Where(c => c.CampoTipo.EsUnico))
                {
                    var valor = _Option.ReglasValidacionCampo[campo.Nombre];
                    var existeSql = $"SELECT COUNT(*) FROM {Sanitize(_Option.TableName)} WHERE {Sanitize(campo.Nombre)} = @{campo.Nombre}_check";
                    var checkParams = new DynamicParameters();
                    checkParams.Add(campo.Nombre + "_check", valor);
                    var existe = await conn.ExecuteScalarAsync<int>(existeSql, checkParams);
                    if (existe > 0)
                    {
                        result.ErrorCode = 409;
                        result.ErrorMessage = $"Ya existe un registro con el valor '{valor}' en el campo '{campo.Nombre}'";
                        result.Message = "Registro duplicado";
                        result.Success = false;
                        result.ValidationErrors.Add(new ValidationError
                        {
                            Field = campo.Nombre,
                            Message = "Registro duplicado",
                            Type = "Unique",
                            AttemptedValue = valor
                        });
                        return result;
                    }
                }

                // Ejecutar consulta
                stopwatch.Start();
                if (returnKey)
                {
                    var insertedId = await conn.ExecuteScalarAsync<int>(sql, _Option.ReglasValidacionCampo);
                    result.Data = new[] { insertedId };
                }
                else
                {
                    await conn.ExecuteAsync(sql, _Option.ReglasValidacionCampo);
                    result.Data = Enumerable.Empty<int>();
                }
                stopwatch.Stop();

                result.TotalRecords = 1;
                result.ErrorCode = 0;
                result.ErrorMessage = "YES";
                result.Message = "YES";
                result.Success = true;

                if (_Option.EnableAudit)
                {
                    RegistrarAuditoria(sql, _parametros, _Option.TableName, Usuario, result, false, stopwatch.ElapsedMilliseconds, "InsertDynamicWithValidationAsync", result.Message);
                }

                return result;
            }
            catch (Exception ex)
            {
                result.Data = Enumerable.Empty<int>();
                result.TotalRecords = 0;
                // Preserve a structured conflict result when UNIQUE rejects a concurrent insert.
                var duplicate = ex is MySql.Data.MySqlClient.MySqlException { Number: 1062 };
                result.ErrorCode = duplicate ? 409 : 500;
                result.ErrorMessage = duplicate ? "Registro duplicado" : $"InsertDynamicWithValidationAsync error: {ex.Message}";
                result.Message = result.ErrorMessage;
                result.Success = false;

                if (_Option.EnableAudit)
                {
                    RegistrarAuditoria(sql, _parametros, _Option.TableName, Usuario, result, false, stopwatch.ElapsedMilliseconds, "InsertDynamicWithValidationAsync", result.Message);
                }

                return result;
            }
            finally
            {
                conn?.Dispose();
            }
        }

        private string Sanitize(string nombreCampo, string proveedorBD)
        {
            switch (proveedorBD?.ToLower())
            {
                case "sqlserver":
                    return $"[{nombreCampo}]";
                case "mysql":
                case "mariadb":
                    return $"`{nombreCampo}`";
                case "postgresql":
                    return $"\"{nombreCampo}\"";
                default:
                    return nombreCampo; // Sin delimitador
            }
        }
        private string Sanitize(string input)
        {
            // Permite letras, números, guiones bajos, puntos y espacios (para alias)
            return Regex.Replace(input, @"[^a-zA-Z0-9_\. ]", "");
        }
        private string InsertSqlServerLockHint(string sql)
        {
            string pattern = @"FROM\s+(\[?\w+\]?)";
            var match = Regex.Match(sql, pattern, RegexOptions.IgnoreCase);

            if (match.Success)
            {
                string tableName = match.Groups[1].Value;
                string lockedTable = $"{tableName} WITH (UPDLOCK)";
                return sql.Replace(tableName, lockedTable);
            }

            return sql;
        }
        public List<ValidationError> ValidarCamposDinamicos(Dictionary<string, object> fields,List<CampoParameterRegla> reglas)
        {
            var errores = new List<ValidationError>();

            try
            {
                if (reglas == null || !reglas.Any())
                    return errores;

                foreach (var regla in reglas)
                {
                    if (!fields.ContainsKey(regla.Nombre))
                        continue;

                    var valor = fields[regla.Nombre];
                    var valorStr = valor?.ToString() ?? string.Empty;

                    if (regla.Reglas != null)
                    {
                        foreach (var r in regla.Reglas)
                        {
                            switch (r.ToLower())
                            {
                                case "required":
                                    if (string.IsNullOrWhiteSpace(valorStr))
                                    {
                                        errores.Add(new ValidationError
                                        {
                                            Field = regla.Nombre,
                                            Message = $"El campo '{regla.Nombre}' es obligatorio.",
                                            Type = "Required",
                                            AttemptedValue = valor
                                        });
                                    }
                                    break;

                                case "emailaddress":
                                    if (!Regex.IsMatch(valorStr, @"^[^@\s]+@[^@\s]+\.[^@\s]+$"))
                                    {
                                        errores.Add(new ValidationError
                                        {
                                            Field = regla.Nombre,
                                            Message = $"El campo '{regla.Nombre}' no tiene formato de correo válido.",
                                            Type = "EmailAddress",
                                            AttemptedValue = valor
                                        });
                                    }
                                    break;

                                case "regex":
                                    if (!string.IsNullOrWhiteSpace(regla.RegexPattern) && !Regex.IsMatch(valorStr, regla.RegexPattern))
                                    {
                                        errores.Add(new ValidationError
                                        {
                                            Field = regla.Nombre,
                                            Message = $"El campo '{regla.Nombre}' no cumple el patrón requerido.",
                                            Type = "Regex",
                                            AttemptedValue = valor
                                        });
                                    }
                                    break;

                                case "range":
                                    if (double.TryParse(valorStr, out double num))
                                    {
                                        if (regla.Min.HasValue && num < regla.Min.Value)
                                        {
                                            errores.Add(new ValidationError
                                            {
                                                Field = regla.Nombre,
                                                Message = $"El valor de '{regla.Nombre}' debe ser mayor o igual a {regla.Min}.",
                                                Type = "Min",
                                                AttemptedValue = valor
                                            });
                                        }
                                        if (regla.Max.HasValue && num > regla.Max.Value)
                                        {
                                            errores.Add(new ValidationError
                                            {
                                                Field = regla.Nombre,
                                                Message = $"El valor de '{regla.Nombre}' debe ser menor o igual a {regla.Max}.",
                                                Type = "Max",
                                                AttemptedValue = valor
                                            });
                                        }
                                    }
                                    break;

                                case "date":
                                    if (DateTime.TryParse(valorStr, out DateTime fecha))
                                    {
                                        if (regla.MinDate.HasValue && fecha < regla.MinDate.Value)
                                        {
                                            errores.Add(new ValidationError
                                            {
                                                Field = regla.Nombre,
                                                Message = $"La fecha de '{regla.Nombre}' debe ser posterior a {regla.MinDate.Value.ToShortDateString()}.",
                                                Type = "MinDate",
                                                AttemptedValue = valor
                                            });
                                        }
                                        if (regla.MaxDate.HasValue && fecha > regla.MaxDate.Value)
                                        {
                                            errores.Add(new ValidationError
                                            {
                                                Field = regla.Nombre,
                                                Message = $"La fecha de '{regla.Nombre}' debe ser anterior a {regla.MaxDate.Value.ToShortDateString()}.",
                                                Type = "MaxDate",
                                                AttemptedValue = valor
                                            });
                                        }
                                    }
                                    break;

                                case "allowedvalues":
                                    if (regla.AllowedValues != null && !regla.AllowedValues.Contains(valorStr))
                                    {
                                        errores.Add(new ValidationError
                                        {
                                            Field = regla.Nombre,
                                            Message = $"El valor '{valorStr}' no está permitido para el campo '{regla.Nombre}'.",
                                            Type = "AllowedValues",
                                            AttemptedValue = valor
                                        });
                                    }
                                    break;

                                case "custom":
                                    if (regla.CustomValidator != null && !regla.CustomValidator.Invoke(valor))
                                    {
                                        errores.Add(new ValidationError
                                        {
                                            Field = regla.Nombre,
                                            Message = $"El campo '{regla.Nombre}' no pasó la validación personalizada.",
                                            Type = "Custom",
                                            AttemptedValue = valor
                                        });
                                    }
                                    break;
                            }
                        }
                    }
                }
            }
            catch (Exception ex)
            {
                errores.Add(new ValidationError
                {
                    Field = "General",
                    Message = $"Ocurrió un error al validar los campos: {ex.Message}",
                    Type = "Error",
                    AttemptedValue = null
                });
            }

            return errores;
        }
        public DynamicParameters ConvertirEntidadADynamicParameters<T>(T entity)
        {
            var parametros = new DynamicParameters();

            try
            {
                if (entity == null)
                    return parametros;

                var tipo = typeof(T);
                foreach (var prop in tipo.GetProperties(BindingFlags.Public | BindingFlags.Instance))
                {
                    if (prop.CanRead)
                    {
                        var nombre = prop.Name;
                        var valor = prop.GetValue(entity);
                        parametros.Add(nombre, valor);
                    }
                }
            }
            catch (Exception ex)
            {
                // Manejo de excepciones en caso de error
                throw new InvalidOperationException("Ocurrió un error al convertir la entidad a DynamicParameters.", ex);
            }

            return parametros;
        }
        public async Task<QueryResult<bool>> UpdateAsync<T>(QueryOptions _Option, T entity, string Usuario)
        {
            var result = new QueryResult<bool>();
            IDbConnection? conn = null;
            var stopwatch = new Stopwatch();
            var _parametros = new DynamicParameters();
            string sql = "";

            try
            {
                // Validaciones básicas
                if (string.IsNullOrWhiteSpace(_Option.TableName))
                    throw new ArgumentException("TableName es obligatorio");

                if (_Option.Filters == null || !_Option.Filters.Any())
                    throw new ArgumentException("Se requiere al menos una condición en Filters para el WHERE.");

                // Validación dinámica
                if (_Option.UseValidateCampos.HasValue && _Option.UseValidateCampos.Value)
                {
                    var errores = ValidarCamposDinamicos(_Option.ReglasValidacionCampo, _Option.CampoParameterRegla);
                    if (errores.Any())
                    {
                        result.ErrorCode = 400;
                        result.ErrorMessage = "Errores de validación";
                        result.Message = "Errores de validación";
                        result.Success = false;
                        result.ValidationErrors = errores;
                        return result;
                    }
                }

                conn = await DBconexion.GetOpenConnectionAsync(_Option.DefaultAlias);

                // Verificación de duplicados
                foreach (var campo in _Option.CampoParameterRegla.Where(c => c.CampoTipo.EsUnico))
                {
                    var valor = _Option.ReglasValidacionCampo[campo.Nombre];
                    var existeSql = $"SELECT COUNT(*) FROM {Sanitize(_Option.TableName)} WHERE {Sanitize(campo.Nombre)} = @{campo.Nombre}_check";
                    var checkParams = new DynamicParameters();
                    checkParams.Add(campo.Nombre + "_check", valor);
                    var existe = await conn.ExecuteScalarAsync<int>(existeSql, checkParams);
                    if (existe > 0)
                    {
                        result.ErrorCode = 409;
                        result.ErrorMessage = $"Ya existe un registro con el valor '{valor}' en el campo '{campo.Nombre}'";
                        result.Message = result.ErrorMessage;
                        result.Success = false;
                        result.ValidationErrors.Add(new ValidationError
                        {
                            Field = campo.Nombre,
                            Message = "Registro duplicado",
                            Type = "Unique",
                            AttemptedValue = valor
                        });
                        return result;
                    }
                }

                DynamicParameters parameters;

                // 🔑 NUEVO: soporte para Dictionary<string, object>
                if (entity is IDictionary<string, object> dictEntity)
                {
                    var setClause = string.Join(",", dictEntity.Keys.Select(k => $"{Sanitize(k)}=@{k}"));
                    var whereClause = string.Join(" AND ", _Option.Filters.Keys.Select(k => $"{Sanitize(k)}=@{k}"));

                    sql = $"UPDATE {Sanitize(_Option.TableName)} SET {setClause} WHERE {whereClause}";

                    parameters = new DynamicParameters();
                    foreach (var kvp in dictEntity)
                        parameters.Add(kvp.Key, kvp.Value);

                    foreach (var kvp in _Option.Filters)
                        parameters.Add(kvp.Key, kvp.Value);
                }
                else
                {
                    // 🔹 Mantener comportamiento actual con clases/objetos anónimos
                    var keyProp = typeof(T).GetProperties()
                        .FirstOrDefault(p => p.GetCustomAttributes(typeof(KeyAttribute), true).Any());

                    var props = keyProp != null
                        ? typeof(T).GetProperties().Where(p => p.Name != keyProp.Name)
                        : typeof(T).GetProperties();

                    var setClause = string.Join(",", props.Select(p => $"{Sanitize(p.Name)}=@{p.Name}"));
                    var whereClause = string.Join(" AND ", _Option.Filters.Keys.Select(k => $"{Sanitize(k)}=@{k}"));

                    sql = $"UPDATE {Sanitize(_Option.TableName)} SET {setClause} WHERE {whereClause}";

                    parameters = new DynamicParameters(entity);
                    foreach (var kvp in _Option.Filters)
                        parameters.Add(kvp.Key, kvp.Value);
                }

                stopwatch.Start();
                var rows = await conn.ExecuteAsync(sql, parameters);
                stopwatch.Stop();

                result.Data = new[] { rows > 0 };
                result.TotalRecords = rows;
                result.ErrorCode = 0;
                result.ErrorMessage = "YES";
                result.Message = "YES";
                result.Success = true;

                if (_Option.EnableAudit)
                {
                    RegistrarAuditoria(sql, parameters, _Option.TableName, Usuario, result, false, stopwatch.ElapsedMilliseconds, "UpdateAsync", result.Message);
                }
                return result;
            }
            catch (Exception ex)
            {
                result.Data = new[] { false };
                result.TotalRecords = 0;
                result.ErrorCode = 500;
                result.ErrorMessage = $"UpdateAsync error: {ex.Message}";
                result.Message = result.ErrorMessage;
                result.Success = false;

                if (_Option.EnableAudit)
                {
                    RegistrarAuditoria(sql, _parametros, _Option.TableName, Usuario, result, false, stopwatch.ElapsedMilliseconds, "UpdateAsync", result.Message);
                }
                return result;
            }
            finally
            {
                conn?.Dispose();
            }
        }

        public async Task<QueryResult<bool>> UpdateDynamicWithValidationAsync(QueryOptions _Option,string Usuario)
        {
            var result = new QueryResult<bool>();
            IDbConnection? conn = null;
            var stopwatch = new Stopwatch();
            var _parametros = new DynamicParameters();
            string sql = "";

            try
            {
                // Validaciones básicas
                if (string.IsNullOrWhiteSpace(_Option.TableName))
                {
                    throw new ArgumentException("TableName es obligatorio");
                }

                if (_Option.Filters == null || !_Option.Filters.Any())
                {
                    throw new ArgumentException("Se requiere al menos una condición en Filters para el WHERE.");
                }

                if (_Option.ReglasValidacionCampo == null || _Option.ReglasValidacionCampo.Count == 0)
                {
                    throw new ArgumentException("No se proporcionaron campos para actualizar.");
                }

                if (_Option.CampoParameterRegla == null || _Option.CampoParameterRegla.Count == 0)
                {
                    throw new ArgumentException("No se proporcionaron reglas de validación.");
                }

                // Obtener conexión a la base de datos
                conn = await DBconexion.GetOpenConnectionAsync(_Option.DefaultAlias);

                // Validación dinámica de campos
                if (_Option.UseValidateCampos.HasValue && _Option.UseValidateCampos.Value)
                {
                    var errores = ValidarCamposDinamicos(_Option.ReglasValidacionCampo, _Option.CampoParameterRegla);
                    if (errores.Any())
                    {
                        result.ValidationErrors = errores;
                        result.ErrorCode = 400;
                        result.ErrorMessage = "Errores de validación";
                        result.Message = "Errores de validación";
                        result.Success = false;
                        result.Data = new[] { false };
                        return result;
                    }
                }

                // Validación de claves únicas
                foreach (var campo in _Option.CampoParameterRegla.Where(c => c.CampoTipo.EsUnico))
                {
                    var valor = _Option.ReglasValidacionCampo[campo.Nombre];
                    var checkParams = new DynamicParameters();
                    checkParams.Add(campo.Nombre + "_check", valor);

                    foreach (var kvp in _Option.Filters)
                    {
                        checkParams.Add(kvp.Key + "_exclude", kvp.Value);
                    }

                    var whereClause = $"{Sanitize(campo.Nombre)} = @{campo.Nombre}_check AND " +
                                      string.Join(" AND ", _Option.Filters.Keys.Select(k => $"{Sanitize(k)} <> @{k}_exclude"));

                    var existeSql = $"SELECT COUNT(*) FROM {Sanitize(_Option.TableName)} WHERE {whereClause}";
                    var existe = await conn.ExecuteScalarAsync<int>(existeSql, checkParams);

                    if (existe > 0)
                    {
                        if (result.ValidationErrors == null)
                            result.ValidationErrors = new List<ValidationError>();

                        result.ValidationErrors.Add(new ValidationError
                        {
                            Field = campo.Nombre,
                            Message = $"El valor '{valor}' ya existe en el campo '{campo.Nombre}'",
                            Type = "Unique",
                            AttemptedValue = valor
                        });
                        result.Data = new[] { false };
                        result.ErrorCode = 409;
                        result.ErrorMessage = "Violación de clave única";
                        result.Message = "Registro duplicado";
                        result.Success = false;
                        return result;
                    }
                }

                // Construcción de cláusulas SET y WHERE
                var setClause = string.Join(",", _Option.ReglasValidacionCampo.Keys.Select(k => $"{Sanitize(k)}=@{k}"));
                var whereClauseFinal = string.Join(" AND ", _Option.Filters.Keys.Select(k => $"{Sanitize(k)}=@filter_{k}"));
                sql = $"UPDATE {Sanitize(_Option.TableName)} SET {setClause} WHERE {whereClauseFinal}";

                // Combina parámetros: campos de validación + filtros
                foreach (var kvp in _Option.ReglasValidacionCampo)
                {
                    _parametros.Add(kvp.Key, kvp.Value);
                }

                foreach (var kvp in _Option.Filters)
                {
                    _parametros.Add($"filter_{kvp.Key}", kvp.Value);
                }

                stopwatch.Start();
                var rows = await conn.ExecuteAsync(sql, _parametros);
                stopwatch.Stop();

                result.Data = new[] { rows > 0 };
                result.TotalRecords = rows;
                result.ErrorCode = 0;
                result.ErrorMessage = "YES";
                result.Message = "YES";
                result.Success = true;

                // Auditoría
                if (_Option.EnableAudit)
                {
                    RegistrarAuditoria(sql, _parametros, _Option.TableName, Usuario, result, false, stopwatch.ElapsedMilliseconds, "UpdateDynamicWithValidationAsync", result.Message);
                }

                return result;
            }
            catch (Exception ex)
            {
                result.Data = new[] { false };
                result.TotalRecords = 0;
                result.ErrorCode = 500;
                result.Cause = ex; // Preserve the provider cause for controlled application diagnostics.
                result.ErrorMessage = $"UpdateDynamicWithValidationAsync error: {ex.Message}";
                result.Message = $"UpdateDynamicWithValidationAsync error: {ex.Message}";
                result.Success = false;

                // Auditoría en caso de error
                if (_Option.EnableAudit)
                {
                    RegistrarAuditoria(sql, _parametros, _Option.TableName, Usuario, result, false, stopwatch.ElapsedMilliseconds, "UpdateDynamicWithValidationAsync", result.Message);
                }

                return result;
            }
            finally
            {
                conn?.Dispose();
            }
        }
        public async Task<QueryResult<bool>> UpdateBeginTransAsync(
            QueryOptions _Option,
            IDbConnection conn,
            IDbTransaction trans,
            string Usuario)
        {
            var result = new QueryResult<bool>();
            var stopwatch = new Stopwatch();
            var parameters = new DynamicParameters();
            string sql = string.Empty;

            try
            {
                if (string.IsNullOrWhiteSpace(_Option.TableName))
                {
                    throw new ArgumentException("TableName es obligatorio");
                }

                if (_Option.UpdateValues == null || !_Option.UpdateValues.Any())
                {
                    throw new ArgumentException("UpdateValues es obligatorio para UpdateBeginTransAsync.");
                }

                if (_Option.Filters == null || !_Option.Filters.Any())
                {
                    throw new ArgumentException("Filters es obligatorio para UpdateBeginTransAsync.");
                }

                var setClause = string.Join(
                    ",",
                    _Option.UpdateValues.Keys.Select(k => $"{Sanitize(k)}=@upd_{k}"));

                var whereClause = string.Join(
                    " AND ",
                    _Option.Filters.Keys.Select(k => $"{Sanitize(k)}=@f_{k}"));

                sql = $"UPDATE {Sanitize(_Option.TableName)} SET {setClause} WHERE {whereClause}";

                foreach (var kvp in _Option.UpdateValues)
                {
                    parameters.Add($"upd_{kvp.Key}", kvp.Value);
                }

                foreach (var kvp in _Option.Filters)
                {
                    parameters.Add($"f_{kvp.Key}", kvp.Value);
                }

                stopwatch.Start();
                var rows = await conn.ExecuteAsync(sql, parameters, trans);
                stopwatch.Stop();

                result.Data = new[] { rows > 0 };
                result.TotalRecords = rows;
                result.ErrorCode = 0;
                result.ErrorMessage = "YES";
                result.Message = "YES";
                result.Success = true;

                if (_Option.EnableAudit)
                {
                    RegistrarAuditoria(
                        sql,
                        parameters,
                        _Option.TableName,
                        Usuario,
                        result,
                        false,
                        stopwatch.ElapsedMilliseconds,
                        "UpdateBeginTransAsync",
                        result.Message);
                }

                return result;
            }
            catch (Exception ex)
            {
                result.Data = new[] { false };
                result.TotalRecords = 0;
                result.ErrorCode = 500;
                result.ErrorMessage = $"UpdateBeginTransAsync error: {ex.Message}";
                result.Message = result.ErrorMessage;
                result.Success = false;

                if (_Option.EnableAudit)
                {
                    RegistrarAuditoria(
                        sql,
                        parameters,
                        _Option.TableName,
                        Usuario,
                        result,
                        false,
                        stopwatch.ElapsedMilliseconds,
                        "UpdateBeginTransAsync",
                        result.Message);
                }
                return result;
            }
        }
        public async Task<QueryResult<bool>> DeleteBeginTransAsync<T>(QueryOptions _Option,IDbConnection conn,IDbTransaction trans)
        {
            var result = new QueryResult<bool>();
            try
            {
                // Validación básica
                if (string.IsNullOrWhiteSpace(_Option.TableName))
                {
                    throw new ArgumentException("TableName es obligatorio.");
                }

                if (_Option.Filters == null || !_Option.Filters.Any())
                {
                    throw new ArgumentException("Se requiere al menos una condición en Filters para el WHERE.");
                }

                // Obtener proveedor de base de datos
                var provider = DBconexion.ProviderBsd();
                var providerInvoke = provider.ToString().ToLower();
                // Construir cláusula WHERE con soporte para listas
                var whereParts = new List<string>();
                var parameters = new DynamicParameters();

                foreach (var kvp in _Option.Filters)
                {
                    var column = Sanitize(kvp.Key, providerInvoke);
                    var value = kvp.Value;

                    if (value is IEnumerable && !(value is string))
                    {
                        // Lista: usar IN
                        var list = (IEnumerable)value;
                        var paramNames = new List<string>();
                        var index = 0;

                        foreach (var item in list)
                        {
                            var paramName = $"@{kvp.Key}_in_{index}";
                            paramNames.Add(paramName);
                            parameters.Add(paramName.Substring(1), item); // Añadir valor al parámetro
                            index++;
                        }

                        whereParts.Add($"{column} IN ({string.Join(",", paramNames)})");
                    }
                    else
                    {
                        // Valor único
                        whereParts.Add($"{column} = @{kvp.Key}");
                        parameters.Add(kvp.Key, value);
                    }
                }

                var whereClause = string.Join(" AND ", whereParts);
                var tableName = Sanitize(_Option.TableName, providerInvoke);
                var sql = $"DELETE FROM {tableName} WHERE {whereClause}";

                // Ejecutar la consulta
                var rows = await conn.ExecuteAsync(sql, parameters, trans);

                result.Data = new[] { rows > 0 };
                result.TotalRecords = rows;
                result.ErrorCode = 0;
                result.Success = true;
                result.Message = "YES";
                result.ErrorMessage = "YES";

                return result;
            }
            catch (Exception ex)
            {
                result.Data = new[] { false };
                result.Success = false;
                result.TotalRecords = 0;
                result.ErrorCode = 500;
                result.Message = $"DeleteBeginTransAsync error: {ex.Message}";
                result.ErrorMessage = $"DeleteBeginTransAsync error: {ex.Message}";

                return result;
            }
        }
        public async Task<QueryResult<bool>> DeleteAsync<T>(QueryOptions _Option)
        {
            var result = new QueryResult<bool>();
            IDbConnection conn = null;
            try
            {
                // Validación de la tabla
                if (string.IsNullOrWhiteSpace(_Option.TableName))
                {
                    throw new ArgumentException("TableName es obligatorio.");
                }

                // Validación de los filtros
                if (_Option.Filters == null || !_Option.Filters.Any())
                {
                    throw new ArgumentException("Se requiere al menos una condición en Filters para el WHERE.");
                }

                // Obtener la conexión
                conn = await DBconexion.GetOpenConnectionAsync(_Option.DefaultAlias);

                // Obtener proveedor de base de datos
                var provider = DBconexion.ProviderBsd();
                var providerInvoke = provider.ToString().ToLower();


                // Construcción de la cláusula WHERE con soporte para listas
                var whereParts = new List<string>();
                var parameters = new DynamicParameters();

                foreach (var kvp in _Option.Filters)
                {
                    var column = Sanitize(kvp.Key, providerInvoke);
                    var value = kvp.Value;

                    if (value is IEnumerable && !(value is string))
                    {
                        // Lista: usar IN
                        var list = (IEnumerable)value;
                        var paramNames = new List<string>();
                        var index = 0;

                        foreach (var item in list)
                        {
                            var paramName = $"@{kvp.Key}_in_{index}";
                            paramNames.Add(paramName);
                            parameters.Add(paramName.Substring(1), item); // Añadir cada elemento a los parámetros
                            index++;
                        }

                        whereParts.Add($"{column} IN ({string.Join(",", paramNames)})");
                    }
                    else
                    {
                        // Valor único
                        whereParts.Add($"{column} = @{kvp.Key}");
                        parameters.Add(kvp.Key, value);
                    }
                }

                var whereClause = string.Join(" AND ", whereParts);
                var tableName = Sanitize(_Option.TableName, providerInvoke);
                var sql = $"DELETE FROM {tableName} WHERE {whereClause}";

                // Ejecutar la consulta DELETE
                var rows = await conn.ExecuteAsync(sql, parameters);

                // Preparar el resultado
                result.Data = new[] { rows > 0 };
                result.TotalRecords = rows;
                result.ErrorCode = 0;
                result.Success = true;
                result.Message = "YES";
                result.ErrorMessage = "YES";

                return result;
            }
            catch (Exception ex)
            {
                // Manejo de errores
                result.Data = new[] { false };
                result.Success = false;
                result.TotalRecords = 0;
                result.ErrorCode = 500;
                result.Message = $"DeleteAsync error: {ex.Message}";
                result.ErrorMessage = $"DeleteAsync error: {ex.Message}";

                return result;
            }
            finally
            {
                // Liberar la conexión
                conn?.Dispose();
            }
        }
        public QueryOptions CreateQuery()
        {
            return new QueryOptions();
        }
        public RetBuild BuildSql(QueryOptions _Option, string ProviderBD)
        {
            var retBuild = new  RetBuild { Sql = string.Empty, ErrorCodes = string.Empty }; 
            try
            {
                if (string.IsNullOrWhiteSpace(_Option.TableName))
                {
                    retBuild.ErrorCodes = "Missing table name";
                    return retBuild;
                }

                var columnList = !string.IsNullOrWhiteSpace(_Option.RawSelect)
                    ? _Option.RawSelect.Trim()
                    : _Option.Columns != null && _Option.Columns.Any()
                        ? string.Join(", ", _Option.Columns.Select(c => Sanitize(c)))
                        : "*";

                var sql = $"SELECT {columnList} FROM {Sanitize(_Option.TableName)}";

                if (_Option.Joins != null && _Option.Joins.Any())
                {
                    sql += " " + string.Join(" ", _Option.Joins);
                }

                if (!string.IsNullOrWhiteSpace(_Option.SubQuery))
                {
                    sql += $" {_Option.SubQuery}";
                }

                // Construcción de condiciones
                var conditions = new List<string>();

                // Filtros simples (con soporte LIKE universal)
                if (_Option.Filters != null && _Option.Filters.Count > 0)
                {
                    var finalParams = new Dictionary<string, object>();
                    var filterConditions = new List<string>();

                    foreach (var kvp in _Option.Filters)
                    {
                        var column = Sanitize(kvp.Key);
                        string condition;
                        var valueParam = kvp.Value;

                        if (_Option.UseLikeOperator)
                        {
                            valueParam = "%" + valueParam.ToString() + "%";
                            condition = $"{column} LIKE @{kvp.Key}";
                        }
                        else
                        {
                            condition = $"{column} = @{kvp.Key}";
                        }

                        filterConditions.Add(condition);
                        finalParams[kvp.Key] = valueParam;
                    }

                    var sep = _Option.UseOrOperator ? " OR " : " AND ";
                    var groupedFilters = filterConditions.Count > 1
                        ? $"({string.Join(sep, filterConditions)})"
                        : filterConditions[0];

                    conditions.Add(groupedFilters);

                    _Option.Filters = finalParams;
                }

                // Filtros IN
                if (_Option.MultiValueFilters != null)
                {
                    foreach (var kvp in _Option.MultiValueFilters)
                    {
                        var column = Sanitize(kvp.Key);
                        var paramNames = kvp.Value.Select((v, i) => $"@{kvp.Key}_in{i}").ToList();
                        conditions.Add($"{column} IN ({string.Join(", ", paramNames)})");
                    }
                }

                // Filtros avanzados
                if (_Option.AdvancedFilters != null)
                {
                    foreach (var af in _Option.AdvancedFilters)
                    {
                        var column = Sanitize(af.Column);
                        var op = af.Operators.ToUpper();
                        var condition = op == "IS NULL" || op == "IS NOT NULL"
                            ? $"{column} {op}"
                            : $"{column} {op} @{af.Column}";
                        conditions.Add(condition);
                    }
                }

                // Filtros agrupados
                if (_Option.FilterGroups != null)
                {
                    foreach (var group in _Option.FilterGroups)
                    {
                        var groupConds = new List<string>();
                        foreach (var item in group.Conditions)
                        {
                            if (item is AdvancedFilterCondition af)
                            {
                                var column = Sanitize(af.Column);
                                var op = af.Operators.ToUpper();
                                var condition = op == "IS NULL" || op == "IS NOT NULL"
                                    ? $"{column} {op}"
                                    : $"{column} {op} @{af.Column}";
                                groupConds.Add(condition);
                            }
                        }

                        var sep = group.UseOrOperator ? " OR " : " AND ";
                        conditions.Add($"({string.Join(sep, groupConds)})");
                    }
                }

                // WHERE final
                if (conditions.Any())
                {
                    var sep = _Option.UseOrOperator ? " OR " : " AND ";
                    sql += " WHERE " + string.Join(sep, conditions);
                }

                // Subconsultas
                if (_Option.RawConditions != null && _Option.RawConditions.Count > 0)
                {
                    sql += " " + string.Join(" ", _Option.RawConditions);
                }

                // GROUP BY
                if (_Option.GroupBy != null && _Option.GroupBy.Any())
                {
                    sql += " GROUP BY " + string.Join(", ", _Option.GroupBy.Select(g => Sanitize(g)));
                }

                // HAVING
                if (_Option.HavingConditions != null && _Option.HavingConditions.Any())
                {
                    sql += " HAVING " + string.Join(" AND ", _Option.HavingConditions);
                }

                // ORDER BY
                if (_Option.OrderByFields != null && _Option.OrderByFields.Any())
                {
                    var orderClause = string.Join(", ", _Option.OrderByFields.Select(f =>
                      $"{Sanitize(f.Column)} {(f.Direction?.ToUpper() == "DESC" ? "DESC" : "ASC")}"
                    ));

                    sql += $" ORDER BY {orderClause}";
                }

                // LIMIT / OFFSET
                if (_Option.Limit.HasValue)
                {
                    switch (ProviderBD.ToLower())
                    {
                        case "sqlserver":
                            if (columnList.StartsWith("DISTINCT ", StringComparison.OrdinalIgnoreCase))
                            {
                                sql = sql.Replace(
                                    $"SELECT {columnList}",
                                    $"SELECT DISTINCT TOP {_Option.Limit.Value} {columnList["DISTINCT ".Length..]}");
                            }
                            else
                            {
                                sql = sql.Replace($"SELECT {columnList}", $"SELECT TOP {_Option.Limit.Value} {columnList}");
                            }
                            break;
                        case "mysql":
                        case "postgresql":
                            sql += $" LIMIT {_Option.Limit.Value}";
                            if (_Option.Offset.HasValue)
                            {
                                sql += $" OFFSET {_Option.Offset.Value}";
                            }
                            break;
                    }
                }

                retBuild.ErrorCodes = "YES";
                retBuild.Sql = sql;
                return retBuild;
            }
            catch (Exception ex)
            {
                retBuild.ErrorCodes = ex.Message;
                retBuild.Sql = "";
                return retBuild;
            }
        }

        private static DynamicParameters BuildQueryParameters(QueryOptions option)
        {
            var dynamicParams = new DynamicParameters();

            if (option.Filters != null)
            {
                foreach (var kvp in option.Filters)
                {
                    dynamicParams.Add(kvp.Key, kvp.Value);
                }
            }

            if (option.MultiValueFilters != null)
            {
                foreach (var kvp in option.MultiValueFilters)
                {
                    for (var i = 0; i < kvp.Value.Count; i++)
                    {
                        dynamicParams.Add($"{kvp.Key}_in{i}", kvp.Value[i]);
                    }
                }
            }

            if (option.RawParameters != null)
            {
                foreach (var kvp in option.RawParameters)
                {
                    dynamicParams.Add(kvp.Key, kvp.Value);
                }
            }

            return dynamicParams;
        }

        private string ConstruirSqlConParametros(string sql, DynamicParameters dynamicParams)
        {
            // Implementa la lógica para construir SQL con los parámetros
            return sql; // Este es un ejemplo, ajusta según tu lógica
        }

        private void RegistrarAuditoria<T>(string sql, DynamicParameters dynamicParams, string tableName, string userName, QueryResult<T> result, bool isSuccess, long elapsedTime, string methodName, string errorMessage)
        {
            // Implementa la lógica para registrar auditoría
        }
    }
    public class OperacionTransaccionFront
    {
        public TipoOperacion Tipo { get; set; }
        public List<CamposParamterFront> ValoresFront { get; set; } = new List<CamposParamterFront>();
        public object Entidad { get; set; } = new object();
        public string NombreEntidad { get; set; } = string.Empty;
        public string Sql { get; set; } = string.Empty;
        public Dictionary<string, object> Filtros { get; set; } = new Dictionary<string, object>();
        public object Resultado { get; set; } = new object();
        public string Descripcion { get; set; } = string.Empty;
        public string ProveedorBD { get; set; } = string.Empty;
    }
   
    public enum TipoOperacion
    {
        SelectQuery,
        InsertCommand,
        UpdateCommand
    }

    public class QueryResult<T>
    {
        internal Exception? Cause { get; set; }
        public IEnumerable<T> Data { get; set; } = Enumerable.Empty<T>();
        public int ErrorCode { get; set; }
        public string ErrorMessage { get; set; } = string.Empty;
        public int? TotalRecords { get; set; }
        public SqlAuditLog AuditLog { get; set; } = new SqlAuditLog();
        public string SqlGeneral { get; set; } = string.Empty;
        public string Message { get; set; } = string.Empty;
        public bool Success { get; set; }
        public DatabaseErrorKind ErrorKind { get; set; }
        public List<ValidationError> ValidationErrors { get; set; } = new List<ValidationError>();
    }

    public enum DatabaseErrorKind
    {
        None = 0,
        DuplicateKey = 1,
        Unexpected = 2
    }

    public class AdvancedFilterCondition
    {
        public required string Column { get; set; }
        public required string Operators { get; set; } // Example: ">", "<", "<>", "IS NULL"
        public required object Value { get; set; }
    }

    public class OrderByField
    {
        public required string Column { get; set; }
        public string Direction { get; set; } = "ASC"; // "ASC" or "DESC"
    }

    public class FilterGroup
    {
        public List<object>? Conditions { get; set; } // Can contain FilterGroup or AdvancedFilterCondition
        public bool UseOrOperator { get; set; } = false;
    }

    public class SqlAuditLog
    {
        internal readonly long DurationMs;

        public string Sql { get; set; } = string.Empty;
        public Dictionary<string, object>? Parameters { get; set; }
        public DateTime ExecutedAt { get; set; }
        public string UserId { get; set; } = string.Empty;
        public string TableName { get; set; } = string.Empty;
        public long DuracionMs { get; set; }
        public string Metodo { get; set; } = string.Empty;
        public string Errors { get; set; } = string.Empty;
        public string Method { get; internal set; } = string.Empty;
    }

    public class AuditLog
    {
        public static void Save(SqlAuditLog log)
        {
            // Implementation: save to table, file, etc.
        }
    }

    public class RetBuild
    {
        public required string Sql { get; set; }
        public required string ErrorCodes { get; set; }
    }

    public class QueryOptions
    {
        public bool MapColumnAttributes { get; set; }
        //internal readonly string? DefaultAlias;

        public string TableName { get; set; } = string.Empty;
        public Dictionary<string, object> Filters { get; set; } = new Dictionary<string, object>();
        public int? Limit { get; set; }
        public int? Offset { get; set; }
        public List<string> Columns { get; set; } = new List<string>();
        public string RawSelect { get; set; } = string.Empty;
        public List<string> Joins { get; set; } = new List<string>();
        public string SubQuery { get; set; } = string.Empty;
        public List<string> GroupBy { get; set; } = new List<string>();
        public List<string> HavingConditions { get; set; } = new List<string>();
        public bool UseOrOperator { get; set; } = false;
        public bool UseLikeOperator { get; set; } = false;
        public List<AdvancedFilterCondition> AdvancedFilters { get; set; } = new List<AdvancedFilterCondition>();
        public List<FilterGroup> FilterGroups { get; set; } = new List<FilterGroup>();
        public Dictionary<string, List<object>> MultiValueFilters { get; set; } = new Dictionary<string, List<object>>();
        public List<string> RawConditions { get; set; } = new List<string>();
        public Dictionary<string, object> RawParameters { get; set; } = new Dictionary<string, object>();
        public bool EnableAudit { get; set; } = false;
        public List<OrderByField> OrderByFields { get; set; } = new List<OrderByField>();
        public List<CampoParameterRegla> CampoParameterRegla { get; set; } = new List<CampoParameterRegla>();
        public Dictionary<string, object> ReglasValidacionCampo { get; set; } = new Dictionary<string, object>();
        public bool? UseValidateCampos { get; set; }
        public string DefaultAlias { get; set; } = string.Empty;
        public QueryLockMode LockMode { get; set; } = QueryLockMode.None;
        public Dictionary<string, object?> UpdateValues { get; set; } = new Dictionary<string, object?>();
        public List<string> NullFilters { get; set; } = new List<string>();
        public List<string> NotNullFilters { get; set; } = new List<string>();
        public string IdentityColumn { get; set; } = string.Empty;
    }

    public enum QueryLockMode
    {
        None = 0,
        ForUpdate = 1
    }

    public class CampoParameterRegla
    {
        public required string Nombre { get; set; }
        public List<string> Reglas { get; set; } = new List<string>();
        public required CampoTipo CampoTipo { get; set; }
        public string RegexPattern { get; set; } = string.Empty;
        public List<string> AllowedValues { get; set; } = new List<string>();
        public Func<object, bool> CustomValidator { get; set; } = _ => true;
        public double? Min { get; set; }
        public double? Max { get; set; }
        public DateTime? MinDate { get; set; }
        public DateTime? MaxDate { get; set; }
    }

    public class CampoTipo
    {
        public required string Tipo { get; set; }
        public bool EsUnico { get; set; }
    }
    public class CamposParamterFront
    {
        public required string Nombrecampo { get; set; }
        public required string Valorcampo { get; set; }
    }

}

