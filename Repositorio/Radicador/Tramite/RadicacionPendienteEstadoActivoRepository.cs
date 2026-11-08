using MiApp.DTOs.DTOs.Errors;
using MiApp.DTOs.DTOs.Utilidades;
using MiApp.Models.Models.Radicacion.Tramite;
using MiApp.Repository.DataAccess;
using MiApp.Repository.Repositorio.DataAccess;

namespace MiApp.Repository.Repositorio.Radicador.Tramite
{
    public interface IRadicacionPendienteEstadoActivoRepository
    {
        /// <summary>Consulta los estados activos de la plantilla autorizada para un radicador.</summary>
        /// <param name="idPlantilla">Plantilla backend autorizada.</param>
        /// <param name="idUsuarioRadicacion">Radicador relacionado con el actor autenticado.</param>
        /// <param name="defaultDbAlias">Alias autenticado de Radicación.</param>
        /// <returns>Estados activos con clave concreta del trámite; conserva el contrato anterior ante fallos.</returns>
        Task<AppResponses<List<RadicacionPendienteEstadoActivoRow>>> SolicitaEstadoActivo(
            int idPlantilla,
            int idUsuarioRadicacion,
            string defaultDbAlias);
    }

    public interface IRadicacionPendienteEstadoActivoConDiagnostico
    {
        /// <summary>Consulta los estados activos y conserva internamente la causa disponible del proveedor.</summary>
        /// <param name="idPlantilla">Plantilla backend autorizada.</param>
        /// <param name="idUsuarioRadicacion">Radicador del actor.</param>
        /// <param name="defaultDbAlias">Alias autenticado de Radicación.</param>
        /// <param name="diagnostico">Canal interno de causa que nunca se serializa.</param>
        /// <returns>Estados activos o fallo controlado; el diagnóstico distingue causa conocida y dependencia sin causa.</returns>
        Task<AppResponses<List<RadicacionPendienteEstadoActivoRow>>> ConsultarEstadoActivoConDiagnosticoAsync(
            int idPlantilla, int idUsuarioRadicacion, string defaultDbAlias, DatabaseOperationDiagnostics diagnostico);
    }

    public sealed class RadicacionPendienteEstadoActivoRepository : IRadicacionPendienteEstadoActivoRepository, IRadicacionPendienteEstadoActivoConDiagnostico
    {
        private readonly IDapperCrudEngine _dapperCrudEngine;

        /// <summary>Compone el lector de estados activos con el motor parametrizado existente.</summary>
        /// <param name="dapperCrudEngine">Motor de lectura por alias autenticado.</param>
        public RadicacionPendienteEstadoActivoRepository(IDapperCrudEngine dapperCrudEngine)
        {
            _dapperCrudEngine = dapperCrudEngine;
        }

        /// <summary>Consulta los estados activos de un radicador conservando el contrato público existente.</summary>
        /// <param name="idPlantilla">Plantilla backend autorizada.</param>
        /// <param name="idUsuarioRadicacion">Propietario radicador autorizado.</param>
        /// <param name="defaultDbAlias">Alias autenticado de Radicación.</param>
        /// <returns>Estados con clave concreta del trámite o fallo controlado compatible.</returns>
        public Task<AppResponses<List<RadicacionPendienteEstadoActivoRow>>> SolicitaEstadoActivo(
            int idPlantilla,
            int idUsuarioRadicacion,
            string defaultDbAlias)
            => ConsultarEstadoActivoConDiagnosticoAsync(idPlantilla, idUsuarioRadicacion, defaultDbAlias, new DatabaseOperationDiagnostics());

        /// <summary>Lee estados activos por propietario y plantilla y conserva internamente la causa disponible de la consulta.</summary>
        /// <param name="idPlantilla">Plantilla backend autorizada.</param>
        /// <param name="idUsuarioRadicacion">Propietario radicador autorizado.</param>
        /// <param name="defaultDbAlias">Alias autenticado de Radicación.</param>
        /// <param name="diagnostico">Canal interno de causa disponible, nunca serializado.</param>
        /// <returns>Estados activos o fallo controlado; el canal distingue causa disponible y fallo sin excepción.</returns>
        public async Task<AppResponses<List<RadicacionPendienteEstadoActivoRow>>> ConsultarEstadoActivoConDiagnosticoAsync(
            int idPlantilla, int idUsuarioRadicacion, string defaultDbAlias, DatabaseOperationDiagnostics diagnostico)
        {
            if (string.IsNullOrWhiteSpace(defaultDbAlias))
            {
                return Validation("defaultDbAlias", "DefaultDbAlias requerido");
            }

            try
            {
                var options = ConstruirConsultaEstadoActivo(idPlantilla, idUsuarioRadicacion, defaultDbAlias);
                var result = await _dapperCrudEngine.GetAllAsync<RadicacionPendienteEstadoActivoRow>(options);
                if (!result.Success || result.Data == null)
                {
                    diagnostico.Capture("read-active-state", result.Cause);
                    return new AppResponses<List<RadicacionPendienteEstadoActivoRow>>
                    {
                        success = false,
                        message = "Error al consultar estado activo de radicacion",
                        errors =
                        [
                            new AppError
                            {
                                Field = "id_usuario_radicado",
                                Message = "No fue posible consultar el estado activo de radicacion.",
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
            catch (Exception fallo)
            {
                diagnostico.Capture("read-active-state", fallo);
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

        /// <summary>Construye la lectura parametrizada del activo por propietario y plantilla, proyectando la FK concreta del estado.</summary>
        /// <param name="idPlantilla">Plantilla backend por la que se restringe la lectura.</param>
        /// <param name="idUsuarioRadicacion">Propietario radicador autorizado.</param>
        /// <param name="defaultDbAlias">Alias de datos autenticado.</param>
        /// <returns>Consulta con límite de detección de múltiples activos y sin mutaciones.</returns>
        private static QueryOptions ConstruirConsultaEstadoActivo(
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
                    "ra_rad_estados_modulo_radicacion.tipo_doc_entrante_id_Tipo_Doc_Entrante AS id_tipo_tramite",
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
