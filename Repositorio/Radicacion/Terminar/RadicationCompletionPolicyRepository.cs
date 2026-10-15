using MiApp.DTOs.DTOs.Errors;
using MiApp.DTOs.DTOs.Utilidades;
using MiApp.Models.Models.Radicacion.Terminar;
using MiApp.Repository.DataAccess;

namespace MiApp.Repository.Repositorio.Radicacion.Terminar;

public interface IRadicationCompletionPolicyRepository
{
    Task<AppResponses<RadicationCompletionPolicyRecord>> GetAsync(
        long idEstadoRadicado,
        string defaultDbAlias,
        CancellationToken cancellationToken);
}

public sealed class RadicationCompletionPolicyRepository : IRadicationCompletionPolicyRepository
{
    private readonly IDapperCrudEngine _dapperCrudEngine;

    public RadicationCompletionPolicyRepository(IDapperCrudEngine dapperCrudEngine)
    {
        _dapperCrudEngine = dapperCrudEngine;
    }

    public async Task<AppResponses<RadicationCompletionPolicyRecord>> GetAsync(
        long idEstadoRadicado,
        string defaultDbAlias,
        CancellationToken cancellationToken)
    {
        if (idEstadoRadicado <= 0)
        {
            return Failure(
                "RADICACION_COMPLETION_POLICY_NOT_CONFIGURED",
                "Identificador de estado requerido.",
                "No fue posible consultar la política de terminación.",
                "idEstadoRadicado");
        }

        if (string.IsNullOrWhiteSpace(defaultDbAlias))
        {
            return Failure(
                "RADICACION_COMPLETION_ACCESS_DENIED",
                "Alias de datos no disponible.",
                "No fue posible validar el acceso a la política de terminación.",
                "defaulalias");
        }

        try
        {
            cancellationToken.ThrowIfCancellationRequested();

            var result = await _dapperCrudEngine.GetAllAsync<RadicationCompletionPolicyRecord>(
                BuildOptions(idEstadoRadicado, defaultDbAlias.Trim()));

            cancellationToken.ThrowIfCancellationRequested();

            if (!result.Success)
            {
                return Failure(
                    "RADICACION_RECORD_NOT_FOUND_OR_NOT_AVAILABLE",
                    "La consulta de estado no fue satisfactoria.",
                    "No fue posible consultar la política de terminación.",
                    "idEstadoRadicado");
            }

            var records = result.Data?.Take(2).ToArray() ?? [];
            if (records.Length == 0)
            {
                return Failure(
                    "RADICACION_RECORD_NOT_FOUND_OR_NOT_AVAILABLE",
                    "No se encontró el estado solicitado.",
                    "No fue posible consultar la política de terminación.",
                    "idEstadoRadicado");
            }

            if (records.Length != 1)
            {
                return Failure(
                    "RADICACION_COMPLETION_POLICY_AMBIGUOUS",
                    "Se encontró más de un estado para el identificador solicitado.",
                    "No fue posible determinar una política de terminación única.",
                    "idEstadoRadicado");
            }

            return new AppResponses<RadicationCompletionPolicyRecord>
            {
                success = true,
                message = "OK",
                data = records[0],
                errors = []
            };
        }
        catch (OperationCanceledException)
        {
            throw;
        }
        catch
        {
            return Failure(
                "RADICACION_RECORD_NOT_FOUND_OR_NOT_AVAILABLE",
                "Error técnico sanitizado al consultar el estado.",
                "No fue posible consultar la política de terminación.",
                "idEstadoRadicado");
        }
    }

    private static QueryOptions BuildOptions(long idEstadoRadicado, string defaultDbAlias)
    {
        return new QueryOptions
        {
            TableName = "ra_rad_estados_modulo_radicacion",
            RawSelect = string.Join(", ", new[]
            {
                "ra_rad_estados_modulo_radicacion.id_estado_radicado AS IdEstadoRadicado",
                "ra_rad_estados_modulo_radicacion.id_usuario_radicado AS IdUsuarioRadicador",
                "ra_rad_estados_modulo_radicacion.system_plantilla_radicado_id_Plantilla AS IdPlantilla",
                "COALESCE(ra_rad_estados_modulo_radicacion.tipo_doc_entrante_id_Tipo_Doc_Entrante, 0) AS IdTipoDocEntrante",
                "COALESCE(tipo_doc_entrante.system_plantilla_radicado_id_plantilla, 0) AS IdPlantillaTipoDocEntrante",
                "ra_rad_estados_modulo_radicacion.estado AS Estado",
                "COALESCE(ra_rad_estados_modulo_radicacion.id_tarea_workflow, 0) AS IdTareaWorkflow",
                "COALESCE(tipo_doc_entrante.util_tipo_modulo_envio, 0) AS UtilTipoModuloEnvio",
                "COALESCE(tipo_doc_entrante.requiere_respuesta, 0) AS RequiereRespuesta"
            }),
            Joins =
            [
                "LEFT JOIN tipo_doc_entrante ON tipo_doc_entrante.id_Tipo_Doc_Entrante = ra_rad_estados_modulo_radicacion.tipo_doc_entrante_id_Tipo_Doc_Entrante"
            ],
            Filters = new Dictionary<string, object>
            {
                ["id_estado_radicado"] = idEstadoRadicado
            },
            Limit = 2,
            DefaultAlias = defaultDbAlias
        };
    }

    private static AppResponses<RadicationCompletionPolicyRecord> Failure(
        string code,
        string message,
        string userMessage,
        string field)
    {
        return new AppResponses<RadicationCompletionPolicyRecord>
        {
            success = false,
            message = message,
            data = null!,
            errors =
            [
                new AppError
                {
                    Type = "Repository",
                    Code = code,
                    Message = message,
                    UserMessage = userMessage,
                    Field = field
                }
            ]
        };
    }
}
