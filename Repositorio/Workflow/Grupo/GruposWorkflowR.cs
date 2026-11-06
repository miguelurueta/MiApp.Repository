using MiApp.Repository.Repositorio.DataAccess;

using MiApp.Models.Models.Workflow.Grupo;
using MiApp.Repository.DataAccess;
using MiApp.Repository.ErrorController;
namespace MiApp.Repository.Repositorio.Workflow.Grupo
{
    public interface IGruposWorkflowR
    {
        /// <summary>Consulta el grupo habilitado y verifica que su actividad y ruta existen y pertenecen a la ruta canónica del trámite.</summary>
        /// <param name="idGrupo">Grupo de la cuenta Workflow del actor.</param>
        /// <param name="idRuta">Ruta canónica backend que debe conservar la tarea inicial.</param>
        /// <param name="aliasWorkflow">Alias Workflow validado del servidor.</param>
        /// <param name="diagnostico">Acumulador interno de la causa original del proveedor, sin serialización pública.</param>
        /// <returns>Grupo y actividad coherentes, ausencia sin error de proveedor o fallo con causa preservada.</returns>
        Task<AppResponse<GruposWorkflow>> ConsultarGrupoConActividadEnRutaHabilitadaAsync(
            int idGrupo, int idRuta, string aliasWorkflow, DatabaseOperationDiagnostics diagnostico);

        Task<AppResponse<GruposWorkflow>> SolicitaEstructuraGrupoWorkflow(int idGrupo, string defaultDbAlias);
        Task<AppResponse<GruposWorkflow>> SolicitaIdActividadRelacionadaGrupo(int idGrupo, string defaultDbAlias);

        Task<AppResponse<GruposWorkflow>> SolicitaIdActividadRelacionadaGrupo(int idGrupo, string defaultDbAlias, DatabaseOperationDiagnostics? diagnostic);
    }

    public class GruposWorkflowR : IGruposWorkflowR
    {
        private readonly IDapperCrudEngine _daperCrudEngine;

        public GruposWorkflowR(IDapperCrudEngine daperCrudEngine)
        {
            _daperCrudEngine = daperCrudEngine;
        }

        /// <summary>Consulta el grupo habilitado y verifica que su actividad y ruta existen y pertenecen a la ruta canónica del trámite.</summary>
        /// <param name="idGrupo">Grupo de la cuenta Workflow del actor.</param>
        /// <param name="idRuta">Ruta canónica backend que debe conservar la tarea inicial.</param>
        /// <param name="aliasWorkflow">Alias Workflow validado del servidor.</param>
        /// <param name="diagnostico">Acumulador interno de la causa original del proveedor, sin serialización pública.</param>
        /// <returns>Grupo y actividad coherentes, ausencia sin error de proveedor o fallo con causa preservada.</returns>
        public async Task<AppResponse<GruposWorkflow>> ConsultarGrupoConActividadEnRutaHabilitadaAsync(
            int idGrupo, int idRuta, string aliasWorkflow, DatabaseOperationDiagnostics diagnostico)
        {
            try
            {
                ArgumentOutOfRangeException.ThrowIfNegativeOrZero(idGrupo);
                ArgumentOutOfRangeException.ThrowIfNegativeOrZero(idRuta);
                ArgumentException.ThrowIfNullOrWhiteSpace(aliasWorkflow);
                ArgumentNullException.ThrowIfNull(diagnostico);
                var resultado = await _daperCrudEngine.GetAllAsync<GruposWorkflow>(new QueryOptions
                {
                    TableName = "grupos_workflow grupo",
                    RawSelect = "grupo.Id_Grupo, grupo.Rutas_Workflow_id_Ruta, grupo.Nombre_Grupo, grupo.Fecha_Creacion, grupo.Estado_Grupo, grupo.id_Actividad",
                    Joins = [
                        "INNER JOIN listado_actividades_workflow actividad ON actividad.Id_Actividad = grupo.id_Actividad AND actividad.Rutas_Workflow_id_Ruta = grupo.Rutas_Workflow_id_Ruta",
                        "INNER JOIN rutas_workflow ruta ON ruta.id_Ruta = grupo.Rutas_Workflow_id_Ruta"
                    ],
                    Filters = new() { ["grupo.Id_Grupo"] = idGrupo, ["grupo.Rutas_Workflow_id_Ruta"] = idRuta,
                        ["grupo.Estado_Grupo"] = 1, ["ruta.Estado_Ruta"] = 1 },
                    Limit = 2,
                    DefaultAlias = aliasWorkflow
                });
                if (!resultado.Success) diagnostico.Capture("read-wf-group", resultado.Cause);
                var filas = resultado.Data?.ToArray() ?? [];
                if (filas.Length > 1) diagnostico.Capture("read-wf-group", new InvalidOperationException("Ambiguous workflow group context."));
                return new AppResponse<GruposWorkflow>
                {
                    Success = resultado.Success && !diagnostico.Failed,
                    Message = resultado.Success ? "YES" : "No fue posible consultar el grupo Workflow.",
                    Data = resultado.Success && filas.Length == 1 ? filas[0] : null
                };
            }
            catch (Exception causa)
            {
                diagnostico?.Capture("read-wf-group", causa);
                return new AppResponse<GruposWorkflow> { Success = false, Message = "No fue posible consultar el grupo Workflow." };
            }
        }

        /// <summary>
        /// Solicita la estructura de un grupo workflow
        /// Fecha 2025-10-14
        /// Ing: Miguel Angel Urueta Miranda
        /// </summary>
        public async Task<AppResponse<GruposWorkflow>> SolicitaEstructuraGrupoWorkflow(
            int idGrupo,
            string defaultDbAlias)
        {
            var resultado = new QueryResult<GruposWorkflow>();

            try
            {
                var queryOptions = new QueryOptions
                {
                    TableName = "grupos_workflow",
                    Filters = new Dictionary<string, object>
                    {
                        { "Id_Grupo", idGrupo }
                    },
                    OrderByFields = new List<OrderByField>
                    {
                        new OrderByField { Column = "Id_Grupo", Direction = "DESC" }
                    },
                    Limit = 1,
                    DefaultAlias = defaultDbAlias
                };

                var resultadoD = await _daperCrudEngine.GetAllAsync<GruposWorkflow>(queryOptions);

                if (resultadoD.Success && resultadoD.Data != null && resultadoD.Data.Any())
                {
                    return new AppResponse<GruposWorkflow>
                    {
                        Success = true,
                        Message = "YES",
                        Data = resultadoD.Data.FirstOrDefault(),
                        Meta = AppMetaBuilder.Build(resultadoD, 1, 1, "GruposWorkflowR.SolicitaEstructuraGrupoWorkflow", "")
                    };
                }
                else
                {
                    return new AppResponse<GruposWorkflow>
                    {
                        Success = false,
                        Message = "Ups, no encontramos tu usuario.",
                        ErrorMessage = resultadoD.Message,
                        Data = null,
                        Meta = AppMetaBuilder.Build(resultadoD, 1, 1, "GruposWorkflowR.SolicitaEstructuraGrupoWorkflow", "")
                    };
                }
            }
            catch (Exception ex)
            {
                return new AppResponse<GruposWorkflow>
                {
                    Success = false,
                    Message = "Error consultando intervalo de alarma.",
                    ErrorMessage = ex.Message,
                    Data = null,
                    Meta = AppMetaBuilder.Build(resultado, 1, 1, "GruposWorkflowR.SolicitaEstructuraGrupoWorkflow", "")
                };
            }
        }

        /// <summary>
        /// Solicita solo el Id_Actividad relacionado al grupo
        /// </summary>
        public async Task<AppResponse<GruposWorkflow>> SolicitaIdActividadRelacionadaGrupo(
            int idGrupo,
            string defaultDbAlias)
            => await SolicitaIdActividadRelacionadaGrupo(idGrupo, defaultDbAlias, null);

        public async Task<AppResponse<GruposWorkflow>> SolicitaIdActividadRelacionadaGrupo(
            int idGrupo,
            string defaultDbAlias, DatabaseOperationDiagnostics? diagnostic)
        {
            var resultado = new QueryResult<GruposWorkflow>();

            try
            {
                var queryOptions = new QueryOptions
                {
                    TableName = "grupos_workflow",
                    Filters = new Dictionary<string, object>
                    {
                        { "Id_Grupo", idGrupo }
                    },
                    OrderByFields = new List<OrderByField>
                    {
                        new OrderByField { Column = "Id_Grupo", Direction = "DESC" }
                    },
                    Limit = 1,
                    DefaultAlias = defaultDbAlias,
                    Columns = new List<string> { "id_Actividad" }
                };

                var resultadoD = await _daperCrudEngine.GetAllAsync<GruposWorkflow>(queryOptions);
                if (!resultadoD.Success) diagnostic?.Capture("read-wf-group", resultadoD.Cause);

                if (resultadoD.Success && resultadoD.Data != null && resultadoD.Data.Any())
                {
                    return new AppResponse<GruposWorkflow>
                    {
                        Success = true,
                        Message = "YES",
                        Data = resultadoD.Data.FirstOrDefault(),
                        Meta = AppMetaBuilder.Build(resultadoD, 1, 1, "GruposWorkflowR.SolicitaIdActividadRelacionadaGrupo", "")
                    };
                }
                else
                {
                    return new AppResponse<GruposWorkflow>
                    {
                        Success = false,
                        Message = "Ups, no encontramos tu usuario.",
                        ErrorMessage = resultadoD.Message,
                        Data = null,
                        Meta = AppMetaBuilder.Build(resultadoD, 1, 1, "GruposWorkflowR.SolicitaIdActividadRelacionadaGrupo", "")
                    };
                }
            }
            catch (Exception ex)
            {
                diagnostic?.Capture("read-wf-group", ex);
                return new AppResponse<GruposWorkflow>
                {
                    Success = false,
                    Message = "Error consultando intervalo de alarma.",
                    ErrorMessage = ex.Message,
                    Data = null,
                    Meta = AppMetaBuilder.Build(resultado, 1, 1, "GruposWorkflowR.SolicitaIdActividadRelacionadaGrupo", "")
                };
            }
        }
    }
}

