using MiApp.Models.Account;
using MiApp.Repository.DataAccess;

namespace MiApp.Repository.ErrorController
{
    public class AppResponseModules
    {
    }
    // =========================
    // MODELO DE RESPUESTA
    // =========================
    public class AppResponse<T>
    {
        public T? Data { get; set; }
        public bool Success { get; set; }
        public string Message { get; set; } = string.Empty; // Solución CS8618
        public List<object> Errors { get; set; } = new List<object>(); // Solución CS8618
        public AppMeta Meta { get; set; } = new AppMeta(); // Solución CS8618
        public AppMetaTable MetaTable { get; set; } = new AppMetaTable(); // Solución CS8618
        public string ErrorMessage { get; set; } = string.Empty; // Solución CS8618
        public object AuxData { get; set; } = new object(); // Solución CS8618
    }

    public class GeneralError<T>
    {
        public IEnumerable<T> Data { get; set; } = Enumerable.Empty<T>();
        public int ErrorCode { get; set; }
        public string ErrorMessage { get; set; } = string.Empty; // Solución CS8618
        public int? TotalRecords { get; set; }
        public SqlAuditLog? AuditLog { get; set; } // Solución CS8618: permitir nulo
        public string SqlGeneral { get; set; } = string.Empty; // Solución CS8618
    }

    public class AppMeta
    {
        public AppAudit? Audit { get; set; } // Permitir nulo
        public AppPagination? Pagination { get; set; } // Permitir nulo
        public List<ValidationError>? ValidationErrors { get; set; } // Permitir nulo
        public AppDebug? Debug { get; set; } // Permitir nulo
    }

    public class AppMetaTable
    {
        public int TotalRecords { get; set; }
        public AppPagination? Page { get; set; } // Permitir nulo
        public int PageSize { get; set; }
        public int TotalPages { get; set; }
    }

    public class AppAudit
    {
        public string Sql { get; set; } = string.Empty;
        public Dictionary<string, object> Parameters { get; set; } = new Dictionary<string, object>();
        public long DurationMs { get; set; }
        public DateTime ExecutedAt { get; set; }
        public string? UserId { get; set; }
        public string TableName { get; set; } = string.Empty;
        public string Method { get; set; } = string.Empty;
        public string ErrorMessage { get; set; } = string.Empty;
    }

    public class AppPagination
    {
        public int PageNumber { get; set; }
        public int PageSize { get; set; }
        public int TotalRecords { get; set; }
        public int TotalPages { get; set; }
    }

    public class ValidationError
    {
        public string Field { get; set; } = string.Empty;
        public string Message { get; set; } = string.Empty;
        public string Type { get; set; } = string.Empty;
        public object? AttemptedValue { get; set; }
    }

    public class AppDebug
    {
        public string StackTrace { get; set; } = string.Empty;
        public string ExceptionType { get; set; } = string.Empty;
        public string SqlSnapshot { get; set; } = string.Empty;
        public Dictionary<string, object>? Context { get; set; }
    }

    // =========================
    // CONSTRUCTOR DE METADATOS
    // =========================
    public class AppMetaBuilder
    {
        public static AppMetaTable BuildTable(int TotalRecords, int pageSize, int pageNumber, int totalPages,
                                              string metodo = "", string usuarioId = "", List<ValidationError>? validationErrors = null,
                                              AppDebug? debugInfo = null)
        {
            return new AppMetaTable
            {
                PageSize = pageSize,
                TotalRecords = TotalRecords,
                TotalPages = totalPages
            };
        }

        // Reemplaza las líneas:
        // AppAudit audit = null;
        // por:
        // AppAudit? audit = null;

        // En los métodos Build y BuildSingle:

        public static AppMeta Build<T>(QueryResult<T> result, int pageSize, int pageNumber,
                                       string metodo = "", string usuarioId = "", List<ValidationError>? validationErrors = null,
                                       AppDebug? debugInfo = null)
        {
            AppAudit? audit = null;
            if (result.AuditLog != null)
            {
                audit = new AppAudit
                {
                    Sql = result.AuditLog.Sql,
                    Parameters = result.AuditLog.Parameters ?? new Dictionary<string, object>(),
                    DurationMs = result.AuditLog.DurationMs,
                    ExecutedAt = result.AuditLog.ExecutedAt,
                    UserId = string.IsNullOrWhiteSpace(usuarioId) ? result.AuditLog.UserId : usuarioId,
                    TableName = result.AuditLog.TableName,
                    Method = string.IsNullOrWhiteSpace(metodo) ? result.AuditLog.Method : metodo,
                    ErrorMessage = result.AuditLog.Errors
                };
            }

            var total = result.TotalRecords.GetValueOrDefault(0);
            var totalPages = (int)Math.Ceiling(total / (double)pageSize);

            return new AppMeta
            {
                Audit = audit,
                Pagination = new AppPagination
                {
                    PageNumber = pageNumber,
                    PageSize = pageSize,
                    TotalRecords = total,
                    TotalPages = totalPages
                },
                ValidationErrors = validationErrors,
                Debug = debugInfo
            };
        }

        public static AppMeta BuildSingle<T>(QueryResult<T> result, string metodo = "", string usuarioId = "",
                                              List<ValidationError>? validationErrors = null, AppDebug? debugInfo = null)
        {
            AppAudit? audit = null;
            if (result.AuditLog != null)
            {
                audit = new AppAudit
                {
                    Sql = result.AuditLog.Sql,
                    Parameters = result.AuditLog.Parameters ?? new Dictionary<string, object>(),
                    DurationMs = result.AuditLog.DurationMs,
                    ExecutedAt = result.AuditLog.ExecutedAt,
                    UserId = string.IsNullOrWhiteSpace(usuarioId) ? result.AuditLog.UserId : usuarioId,
                    TableName = result.AuditLog.TableName,
                    Method = string.IsNullOrWhiteSpace(metodo) ? result.AuditLog.Method : metodo,
                    ErrorMessage = result.AuditLog.Errors
                };
            }

            return new AppMeta
            {
                Audit = audit,
                Pagination = null,
                ValidationErrors = validationErrors,
                Debug = debugInfo
            };
        }

        internal static AppMeta Build(QueryResult<EmpresaGestionDocumental> resultado, Func<int> count1, Func<int> count2, string v1, string v2)
        {
            throw new NotImplementedException();
        }
    }
}