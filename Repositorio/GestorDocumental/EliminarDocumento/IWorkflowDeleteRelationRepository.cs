using System.Data;
using System.Text.RegularExpressions;
using MiApp.Models.Models.GestorDocumental.EliminarDocumento;
using MiApp.Repository.DataAccess;

namespace MiApp.Repository.Repositorio.GestorDocumental.EliminarDocumento
{
    public interface IWorkflowDeleteRelationRepository
    {
        Task<WorkflowDeleteRelationState> ResolveRelationAsync(
            long idAlmacen,
            string nombreGabinete,
            long idTareaWorkflow,
            int idRutaWorkflow,
            string workflowDbAlias,
            string defaultDbAlias);

        Task<int> UpdateWorkflowReplacementAsync(
            WorkflowDeleteReplacementUpdate update,
            IDbConnection connection,
            IDbTransaction transaction);
    }

    public sealed class WorkflowDeleteRelationRepository : IWorkflowDeleteRelationRepository
    {
        private static readonly Regex SqlIdentifierRegex = new("^[A-Za-z0-9_]+$", RegexOptions.Compiled);
        private readonly IDapperCrudEngine _engine;

        public WorkflowDeleteRelationRepository(IDapperCrudEngine engine)
        {
            _engine = engine;
        }

        public async Task<WorkflowDeleteRelationState> ResolveRelationAsync(
            long idAlmacen,
            string nombreGabinete,
            long idTareaWorkflow,
            int idRutaWorkflow,
            string workflowDbAlias,
            string defaultDbAlias)
        {
            if (idAlmacen <= 0)
            {
                throw new ArgumentException("IdAlmacen invalido", nameof(idAlmacen));
            }

            if (idTareaWorkflow <= 0)
            {
                return WorkflowDeleteRelationState.NoTask();
            }

            var gabinete = NormalizeIdentifier(nombreGabinete, nameof(nombreGabinete));
            var workflowAlias = NormalizeAlias(workflowDbAlias);
            var alias = NormalizeAlias(defaultDbAlias);
            var route = await ResolveRouteAsync(idTareaWorkflow, idRutaWorkflow, workflowAlias);
            if (route == null)
            {
                return new WorkflowDeleteRelationState
                {
                    HasWorkflowTaskHint = true,
                    IdTareaWorkflow = idTareaWorkflow,
                    IdRutaWorkflow = idRutaWorkflow,
                    HasRelationRow = false
                };
            }

            var relation = await GetRelationRowAsync(idTareaWorkflow, route.NombreRuta, workflowAlias);
            if (relation == null)
            {
                return new WorkflowDeleteRelationState
                {
                    HasWorkflowTaskHint = true,
                    IdTareaWorkflow = idTareaWorkflow,
                    IdRutaWorkflow = route.IdRutaWorkflow,
                    NombreRuta = route.NombreRuta,
                    HasRelationRow = false
                };
            }

            if (relation.IdImagen <= 0 || relation.IdImagen != idAlmacen)
            {
                return new WorkflowDeleteRelationState
                {
                    HasWorkflowTaskHint = true,
                    HasRelationRow = true,
                    IdTareaWorkflow = idTareaWorkflow,
                    IdRutaWorkflow = route.IdRutaWorkflow,
                    NombreRuta = route.NombreRuta,
                    Radicado = relation.Radicado,
                    IdImagen = relation.IdImagen,
                    IdGabinete = relation.IdGabinete,
                    IsPrincipalDocument = false
                };
            }

            var replacement = string.IsNullOrWhiteSpace(relation.Radicado)
                ? null
                : await GetReplacementDocumentAsync(
                    gabinete,
                    relation.Radicado.Trim(),
                    idAlmacen,
                    alias);

            return new WorkflowDeleteRelationState
            {
                HasWorkflowTaskHint = true,
                HasRelationRow = true,
                IdTareaWorkflow = idTareaWorkflow,
                IdRutaWorkflow = route.IdRutaWorkflow,
                NombreRuta = route.NombreRuta,
                Radicado = relation.Radicado,
                IdImagen = relation.IdImagen,
                IdGabinete = relation.IdGabinete,
                IsPrincipalDocument = true,
                HasReplacementCandidate = replacement.HasValue,
                ReplacementDocumentId = replacement ?? 0
            };
        }

        public async Task<int> UpdateWorkflowReplacementAsync(
            WorkflowDeleteReplacementUpdate update,
            IDbConnection connection,
            IDbTransaction transaction)
        {
            if (update == null)
            {
                throw new ArgumentNullException(nameof(update));
            }

            if (connection == null)
            {
                throw new ArgumentNullException(nameof(connection));
            }

            if (transaction == null)
            {
                throw new ArgumentNullException(nameof(transaction));
            }

            if (connection.State != ConnectionState.Open)
            {
                throw new InvalidOperationException("Connection no esta abierta");
            }

            var ruta = NormalizeIdentifier(update.NombreRuta, nameof(update.NombreRuta));
            var workflowAlias = NormalizeAlias(update.WorkflowDbAlias);
            if (update.IdTareaWorkflow <= 0 ||
                update.CurrentDocumentId <= 0 ||
                update.ReplacementDocumentId <= 0)
            {
                throw new ArgumentException("Payload workflow replacement invalido", nameof(update));
            }

            var result = await _engine.UpdateBeginTransAsync(
                new QueryOptions
                {
                    TableName = $"dat_adic_tar{ruta}",
                    DefaultAlias = workflowAlias,
                    Filters = new Dictionary<string, object>
                    {
                        ["INICIO_TAREAS_WORKFLOW_ID_TAREA"] = update.IdTareaWorkflow,
                        ["ID_IMAGEN"] = update.CurrentDocumentId
                    },
                    UpdateValues = new Dictionary<string, object?>
                    {
                        ["ID_IMAGEN"] = update.ReplacementDocumentId
                    }
                },
                connection,
                transaction,
                "WorkflowDeleteRelationRepository");

            if (result == null || !result.Success)
            {
                throw new InvalidOperationException(result?.ErrorMessage ?? "No fue posible actualizar relacion workflow");
            }

            return result.TotalRecords ?? 0;
        }

        private async Task<WorkflowDeleteRouteRow?> ResolveRouteAsync(
            long idTareaWorkflow,
            int idRutaWorkflow,
            string defaultDbAlias)
        {
            var routeId = idRutaWorkflow;
            if (routeId <= 0)
            {
                var taskResult = await _engine.GetAllAsync<WorkflowDeleteTaskRouteRow>(
                    new QueryOptions
                    {
                        TableName = "INICIO_TAREAS_WORKFLOW",
                        DefaultAlias = defaultDbAlias,
                        Columns =
                        [
                            "Rutas_Workflow_id_Ruta AS IdRutaWorkflow"
                        ],
                        Filters = new Dictionary<string, object>
                        {
                            ["ID_TAREA"] = idTareaWorkflow
                        },
                        Limit = 1
                    });

                if (taskResult == null || !taskResult.Success)
                {
                    throw new InvalidOperationException(taskResult?.ErrorMessage ?? "No fue posible resolver ruta workflow desde tarea");
                }

                routeId = taskResult.Data.FirstOrDefault()?.IdRutaWorkflow ?? 0;
            }

            if (routeId <= 0)
            {
                return null;
            }

            var routeResult = await _engine.GetAllAsync<WorkflowDeleteRouteRow>(
                new QueryOptions
                {
                    TableName = "rutas_workflow",
                    DefaultAlias = defaultDbAlias,
                    Columns =
                    [
                        "id_Ruta AS IdRutaWorkflow",
                        "Nombre_Ruta AS NombreRuta"
                    ],
                    Filters = new Dictionary<string, object>
                    {
                        ["id_Ruta"] = routeId
                    },
                    Limit = 1
                });

            if (routeResult == null || !routeResult.Success)
            {
                throw new InvalidOperationException(routeResult?.ErrorMessage ?? "No fue posible resolver ruta workflow");
            }

            var route = routeResult.Data.FirstOrDefault();
            if (route == null || string.IsNullOrWhiteSpace(route.NombreRuta))
            {
                return null;
            }

            route.NombreRuta = NormalizeIdentifier(route.NombreRuta, nameof(route.NombreRuta));
            return route;
        }

        private async Task<WorkflowDeleteRelationRow?> GetRelationRowAsync(
            long idTareaWorkflow,
            string nombreRuta,
            string defaultDbAlias)
        {
            var ruta = NormalizeIdentifier(nombreRuta, nameof(nombreRuta));
            var result = await _engine.GetAllAsync<WorkflowDeleteRelationRow>(
                new QueryOptions
                {
                    TableName = $"dat_adic_tar{ruta}",
                    DefaultAlias = defaultDbAlias,
                    Columns =
                    [
                        "RADICADO AS Radicado",
                        "INICIO_TAREAS_WORKFLOW_ID_TAREA AS IdTareaWorkflow",
                        "ID_IMAGEN AS IdImagen",
                        "ID_GABINETE AS IdGabinete"
                    ],
                    Filters = new Dictionary<string, object>
                    {
                        ["INICIO_TAREAS_WORKFLOW_ID_TAREA"] = idTareaWorkflow
                    },
                    Limit = 1
                });

            if (result == null || !result.Success)
            {
                throw new InvalidOperationException(result?.ErrorMessage ?? "No fue posible resolver relacion workflow");
            }

            return result.Data.FirstOrDefault();
        }

        private async Task<long?> GetReplacementDocumentAsync(
            string nombreGabinete,
            string radicado,
            long idAlmacen,
            string defaultDbAlias)
        {
            var gabinete = NormalizeIdentifier(nombreGabinete, nameof(nombreGabinete));
            var result = await _engine.GetAllAsync<WorkflowDeleteReplacementRow>(
                new QueryOptions
                {
                    TableName = gabinete,
                    DefaultAlias = defaultDbAlias,
                    Columns =
                    [
                        "ID AS IdAlmacen"
                    ],
                    Filters = new Dictionary<string, object>
                    {
                        ["ENLASE"] = radicado.Trim()
                    },
                    RawConditions =
                    [
                        $"AND ID <> {idAlmacen}"
                    ],
                    OrderByFields =
                    [
                        new OrderByField { Column = "ID", Direction = "DESC" }
                    ],
                    Limit = 1
                });

            if (result == null || !result.Success)
            {
                throw new InvalidOperationException(result?.ErrorMessage ?? "No fue posible resolver documento sustituto workflow");
            }

            return result.Data.FirstOrDefault()?.IdAlmacen;
        }

        private static string NormalizeIdentifier(string value, string paramName)
        {
            if (string.IsNullOrWhiteSpace(value))
            {
                throw new ArgumentException($"{paramName} requerido", paramName);
            }

            var normalized = value.Trim();
            if (!SqlIdentifierRegex.IsMatch(normalized))
            {
                throw new ArgumentException($"{paramName} invalido", paramName);
            }

            return normalized;
        }

        private static string NormalizeAlias(string defaultDbAlias)
        {
            if (string.IsNullOrWhiteSpace(defaultDbAlias))
            {
                throw new ArgumentException("DefaultDbAlias requerido", nameof(defaultDbAlias));
            }

            return defaultDbAlias.Trim();
        }
    }

    public sealed class WorkflowDeleteTaskRouteRow
    {
        public int IdRutaWorkflow { get; set; }
    }

    public sealed class WorkflowDeleteRouteRow
    {
        public int IdRutaWorkflow { get; set; }
        public string NombreRuta { get; set; } = string.Empty;
    }

    public sealed class WorkflowDeleteRelationRow
    {
        public string? Radicado { get; set; }
        public long IdTareaWorkflow { get; set; }
        public long IdImagen { get; set; }
        public long IdGabinete { get; set; }
    }

    public sealed class WorkflowDeleteReplacementRow
    {
        public long IdAlmacen { get; set; }
    }
}
