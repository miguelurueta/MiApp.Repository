using MiApp.DTOs.DTOs.Errors;
using MiApp.DTOs.DTOs.Utilidades;
using MiApp.Models.Models.Radicacion.Tramite;
using MiApp.Repository.DataAccess;

namespace MiApp.Repository.Repositorio.Radicador.Tramite
{
    public interface IRadicacionPendienteEstadoActivoRepository
    {
        Task<AppResponses<List<RadicacionPendienteEstadoActivoRow>>> SolicitaEstadoActivo(
            int idPlantilla,
            int idUsuarioRadicacion,
            string defaultDbAlias);
    }

    public sealed class RadicacionPendienteEstadoActivoRepository : IRadicacionPendienteEstadoActivoRepository
    {
        private readonly IDapperCrudEngine _dapperCrudEngine;

        public RadicacionPendienteEstadoActivoRepository(IDapperCrudEngine dapperCrudEngine)
        {
            _dapperCrudEngine = dapperCrudEngine;
        }

        public async Task<AppResponses<List<RadicacionPendienteEstadoActivoRow>>> SolicitaEstadoActivo(
            int idPlantilla,
            int idUsuarioRadicacion,
            string defaultDbAlias)
        {
            if (string.IsNullOrWhiteSpace(defaultDbAlias))
            {
                return Validation("defaultDbAlias", "DefaultDbAlias requerido");
            }

            try
            {
                var options = BuildQueryOptions(idPlantilla, idUsuarioRadicacion, defaultDbAlias);
                var result = await _dapperCrudEngine.GetAllAsync<RadicacionPendienteEstadoActivoRow>(options);
                if (!result.Success || result.Data == null)
                {
                    return new AppResponses<List<RadicacionPendienteEstadoActivoRow>>
                    {
                        success = false,
                        message = "Error al consultar estado activo de radicacion",
                        errors =
                        [
                            new AppError
                            {
                                Field = "id_usuario_radicado",
                                Message = result.Message,
                                Type = "Repository",
                                Code = "RADICACION_ACTIVO_REPOSITORY_ERROR",
                                UserMessage = "No fue posible consultar el estado activo de radicacion."
                            }
                        ],
                        data = []
                    };
                }

                var rows = result.Data.ToList();
                var totalActivos = rows.Count;
                foreach (var row in rows)
                {
                    row.total_activos = totalActivos;
                }

                return new AppResponses<List<RadicacionPendienteEstadoActivoRow>>
                {
                    success = true,
                    message = "OK",
                    errors = [],
                    data = rows
                };
            }
            catch
            {
                return new AppResponses<List<RadicacionPendienteEstadoActivoRow>>
                {
                    success = false,
                    message = "Error al consultar estado activo de radicacion",
                    errors =
                    [
                        new AppError
                        {
                            Field = "id_usuario_radicado",
                            Message = "Error tecnico sanitizado",
                            Type = "Exception",
                            Code = "RADICACION_ACTIVO_REPOSITORY_ERROR",
                            UserMessage = "No fue posible consultar el estado activo de radicacion."
                        }
                    ],
                    data = []
                };
            }
        }

        private static QueryOptions BuildQueryOptions(
            int idPlantilla,
            int idUsuarioRadicacion,
            string defaultDbAlias)
        {
            return new QueryOptions
            {
                TableName = "ra_rad_estados_modulo_radicacion",
                RawSelect = string.Join(", ", new[]
                {
                    "ra_rad_estados_modulo_radicacion.id_estado_radicado AS id_estado_radicado",
                    "ra_rad_estados_modulo_radicacion.id_radicado AS id_radicado",
                    "ra_rad_estados_modulo_radicacion.consecutivo_radicado AS consecutivo_radicado",
                    "COALESCE(ra_rad_estados_modulo_radicacion.id_tarea_workflow, 0) AS id_tarea_workflow",
                    "ra_rad_estados_modulo_radicacion.estado AS estado",
                    "ra_rad_estados_modulo_radicacion.remitente AS remitente",
                    "ra_rad_estados_modulo_radicacion.system_plantilla_radicado_id_Plantilla AS system_plantilla_radicado_id_Plantilla",
                    "ra_rad_estados_modulo_radicacion.tipo_plantilla_radicado AS tipo_plantilla_radicado",
                    "ra_rad_estados_modulo_radicacion.tipo_doc_entrante_id_Tipo_Doc_Entrante AS tipo_doc_entrante_id_Tipo_Doc_Entrante",
                    "COALESCE(tde.Descripcion_Doc, '') AS tramite",
                    "tde.id_gabinete AS id_gabinete",
                    "tde.nombre_gabinete_workflow AS nombre_gabinete",
                    "tde.tipo_tramite AS id_tipo_tramite",
                    "COALESCE(tde.nombre_tramite, tde.Descripcion_Doc, '') AS nombre_tramite",
                    "CASE WHEN tde.id_ruta > 0 THEN tde.id_ruta ELSE NULL END AS id_ruta_workflow_configurada",
                    "COALESCE(spr.util_estado_pendiente_rad, 0) AS util_estado_pendiente_rad",
                    "0 AS total_activos"
                }),
                Joins =
                [
                    "LEFT JOIN tipo_doc_entrante AS tde ON tde.id_Tipo_Doc_Entrante = ra_rad_estados_modulo_radicacion.tipo_doc_entrante_id_Tipo_Doc_Entrante",
                    "LEFT JOIN system_plantilla_radicado AS spr ON spr.id_Plantilla = ra_rad_estados_modulo_radicacion.system_plantilla_radicado_id_Plantilla"
                ],
                RawConditions =
                [
                    "WHERE ra_rad_estados_modulo_radicacion.estado = @estado",
                    "AND ra_rad_estados_modulo_radicacion.id_usuario_radicado = @idUsuarioRadicacion",
                    "AND ra_rad_estados_modulo_radicacion.system_plantilla_radicado_id_Plantilla = @idPlantilla"
                ],
                RawParameters = new Dictionary<string, object>
                {
                    { "estado", 0 },
                    { "idUsuarioRadicacion", idUsuarioRadicacion },
                    { "idPlantilla", idPlantilla }
                },
                OrderByFields =
                [
                    new OrderByField
                    {
                        Column = "id_estado_radicado",
                        Direction = "DESC"
                    }
                ],
                Limit = 2,
                DefaultAlias = defaultDbAlias
            };
        }

        private static AppResponses<List<RadicacionPendienteEstadoActivoRow>> Validation(
            string field,
            string message)
        {
            return new AppResponses<List<RadicacionPendienteEstadoActivoRow>>
            {
                success = false,
                message = message,
                errors =
                [
                    new AppError
                    {
                        Field = field,
                        Message = message,
                        Type = "Validation",
                        Code = "RADICACION_ACTIVO_VALIDATION",
                        UserMessage = message
                    }
                ],
                data = []
            };
        }
    }
}
