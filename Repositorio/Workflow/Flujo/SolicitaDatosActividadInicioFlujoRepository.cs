using MiApp.Repository.Repositorio.DataAccess;
using MiApp.DTOs.DTOs.Errors;
using MiApp.DTOs.DTOs.Utilidades;
using MiApp.Models.Models.Workflow.Flujo;
using MiApp.Repository.DataAccess;

namespace MiApp.Repository.Repositorio.Workflow.Flujo
{
    /// <summary>
    /// Repository de migracion de la funcion legacy Solicita_datos_actividad_inicio_flujo.
    /// </summary>
    public interface ISolicitaDatosActividadInicioFlujoRepository
    {
        /// <summary>
        /// Consulta la actividad de inicio configurada para un flujo workflow.
        /// </summary>
        Task<AppResponses<SolicitaDatosActividadInicioFlujo>> SolicitaDatosActividadInicioFlujoAsync(
            int idFlujoTrabajo,
            string defaultDbAlias);

        Task<AppResponses<SolicitaDatosActividadInicioFlujo>> SolicitaDatosActividadInicioFlujoAsync(
            int idFlujoTrabajo,
            string defaultDbAlias, DatabaseOperationDiagnostics? diagnostic);
    }

    public sealed class SolicitaDatosActividadInicioFlujoRepository : ISolicitaDatosActividadInicioFlujoRepository
    {
        private readonly IDapperCrudEngine _dapperCrudEngine;

        public SolicitaDatosActividadInicioFlujoRepository(IDapperCrudEngine dapperCrudEngine)
        {
            _dapperCrudEngine = dapperCrudEngine;
        }

        public async Task<AppResponses<SolicitaDatosActividadInicioFlujo>> SolicitaDatosActividadInicioFlujoAsync(
            int idFlujoTrabajo,
            string defaultDbAlias)
            => await SolicitaDatosActividadInicioFlujoAsync(idFlujoTrabajo, defaultDbAlias, null);

        public async Task<AppResponses<SolicitaDatosActividadInicioFlujo>> SolicitaDatosActividadInicioFlujoAsync(
            int idFlujoTrabajo,
            string defaultDbAlias, DatabaseOperationDiagnostics? diagnostic)
        {
            try
            {
                if (idFlujoTrabajo <= 0)
                {
                    return Validation("idFlujoTrabajo", "IdFlujoTrabajo requerido");
                }

                if (string.IsNullOrWhiteSpace(defaultDbAlias))
                {
                    return Validation("defaultDbAlias", "DefaultDbAlias requerido");
                }

                var queryOptions = new QueryOptions
                {
                    TableName = "wf_registro_actividaes_flujos_trabajo",
                    RawSelect = string.Join(", ",
                    [
                        "ID_REGISTRO_ACTIVIDAD_FLUJO_TRABAJO AS IdRegistroActividadFlujoTrabajo",
                        "listado_actividades_workflow_Id_Actividad AS IdActividadFlujoTrabajo",
                        "COALESCE(ID_USUARIO_WORKFLOW, 0) AS IdUsuarioWorkflowFlujoTrabajo"
                    ]),
                    Filters = new Dictionary<string, object>
                    {
                        ["wf_flujos_trabajo_ID_WF_FLUJOS_TRABAJO"] = idFlujoTrabajo,
                        ["ACTIVIDAD_INICIO"] = 1
                    },
                    Limit = 1,
                    DefaultAlias = defaultDbAlias.Trim()
                };

                var queryResult = await _dapperCrudEngine.GetAllAsync<SolicitaDatosActividadInicioFlujo>(queryOptions);
                if (!queryResult.Success) diagnostic?.Capture("read-wf-initial-activity", queryResult.Cause);
                if (queryResult == null || !queryResult.Success)
                {
                    return new AppResponses<SolicitaDatosActividadInicioFlujo>
                    {
                        success = false,
                        message = "Función Solicita_datos_actividad_inicio_flujo dice : " + (queryResult?.Message ?? "Sin respuesta de base de datos"),
                        data = Empty(),
                        errors =
                        [
                            new AppError
                            {
                                Type = "Solicitud",
                                Field = "idFlujoTrabajo",
                                Message = queryResult?.Message ?? "Sin respuesta de base de datos"
                            }
                        ]
                    };
                }

                var row = queryResult.Data?.FirstOrDefault();
                if (row == null)
                {
                    return new AppResponses<SolicitaDatosActividadInicioFlujo>
                    {
                        success = true,
                        message = "Sin resultados",
                        data = Empty(),
                        errors = []
                    };
                }

                return new AppResponses<SolicitaDatosActividadInicioFlujo>
                {
                    success = true,
                    message = "YES",
                    data = row,
                    errors = []
                };
            }
            catch (Exception ex)
            {
                diagnostic?.Capture("read-wf-initial-activity", ex);
                return new AppResponses<SolicitaDatosActividadInicioFlujo>
                {
                    success = false,
                    message = "Inconsistencia general función Solicita_datos_actividad_inicio_flujo " + ex.Message,
                    data = Empty(),
                    errors =
                    [
                        new AppError
                        {
                            Type = "Exception",
                            Field = "idFlujoTrabajo",
                            Message = ex.Message
                        }
                    ]
                };
            }
        }

        private static AppResponses<SolicitaDatosActividadInicioFlujo> Validation(string field, string message)
        {
            return new AppResponses<SolicitaDatosActividadInicioFlujo>
            {
                success = false,
                message = message,
                data = Empty(),
                errors =
                [
                    new AppError
                    {
                        Type = "Validation",
                        Field = field,
                        Message = message
                    }
                ]
            };
        }

        private static SolicitaDatosActividadInicioFlujo Empty()
        {
            return new SolicitaDatosActividadInicioFlujo
            {
                IdRegistroActividadFlujoTrabajo = 0,
                IdActividadFlujoTrabajo = 0,
                IdUsuarioWorkflowFlujoTrabajo = 0
            };
        }
    }
}
