using MiApp.Models.Models.GestionCorrespondencia.GestionSolicitud.AgentContext;
using MiApp.Repository.DataAccess;
using MiApp.Repository.Repositorio.DataAccess;

namespace MiApp.Repository.Repositorio.GestionCorrespondencia.GestionSolicitud.AgentContext;

/// <summary>Lee candidatas de respuesta para acreditar su responsabilidad en el servicio.</summary>
public interface ISolicitudDocumentalContextRepository
{
    /// <summary>Consulta hasta dos filas para detectar ambigüedad, sin exigir estados de Radicación.</summary>
    /// <param name="radicado">Radicado opcional cuando existe referencia de respuesta.</param>
    /// <param name="idRespuestaRadicado">Clave opcional exacta de respuesta.</param>
    /// <param name="alias">Alias acreditado exclusivamente por el servidor.</param>
    /// <param name="cancelacion">Cancelación comprobada antes y después del motor legacy.</param>
    /// <returns>Candidatas internas; su existencia no acredita autorización.</returns>
    Task<IReadOnlyList<SolicitudRespuestaContextoRow>> ConsultarContextosRespuestaAsync(string? radicado,
        long? idRespuestaRadicado, string alias, CancellationToken cancelacion = default);
}

/// <summary>Adaptación aditiva de lectura con QueryOptions y parámetros; no ejecuta DDL ni escribe.</summary>
/// <param name="motor">Motor Dapper compartido.</param>
public sealed class SolicitudDocumentalContextRepository(IDapperCrudEngine motor) : ISolicitudDocumentalContextRepository
{
    /// <summary>Filtra por las referencias recibidas y conserva la causa original del motor en memoria.</summary>
    /// <param name="radicado">Relación del caso, opcional si se informa la clave exacta.</param>
    /// <param name="idRespuestaRadicado">Clave positiva opcional.</param>
    /// <param name="alias">Alias resuelto desde la sesión.</param>
    /// <param name="cancelacion">Cancelación de admisión y entrega de la lectura.</param>
    /// <returns>Máximo dos proyecciones; falla sin convertir un resultado de motor inválido en vacío.</returns>
    public async Task<IReadOnlyList<SolicitudRespuestaContextoRow>> ConsultarContextosRespuestaAsync(string? radicado,
        long? idRespuestaRadicado, string alias, CancellationToken cancelacion = default)
    {
        try
        {
            cancelacion.ThrowIfCancellationRequested();
            if (string.IsNullOrWhiteSpace(alias) || (string.IsNullOrWhiteSpace(radicado) && !idRespuestaRadicado.HasValue)
                || idRespuestaRadicado is <= 0 or > uint.MaxValue) throw new ArgumentException("Referencia de contexto no válida.");
            var filtros = new Dictionary<string, object>();
            if (!string.IsNullOrWhiteSpace(radicado)) filtros["RADICADO"] = radicado.Trim();
            if (idRespuestaRadicado.HasValue) filtros["ID_RESPUESTA_RADICADO"] = idRespuestaRadicado.Value;
            var resultado = await motor.GetAllAsync<SolicitudRespuestaContextoRow>(new QueryOptions
            {
                TableName = "ra_respuesta_radicado", DefaultAlias = alias, EnableAudit = false,
                Columns = ["ID_RESPUESTA_RADICADO AS IdRespuestaRadicado", "RADICADO AS Radicado",
                    "ID_REMIT_DEST_INT AS IdResponsable", "ID_AREA AS IdArea", "ID_RUTA_WF AS IdRutaWorkflow",
                    "ID_TAREA_WF AS IdTareaWorkflow", "GABINETE AS GabineteOrigen", "ID_IMAGEN AS IdDocumentoOrigen"],
                Filters = filtros, Limit = 2
            });
            cancelacion.ThrowIfCancellationRequested();
            if (!resultado.Success || resultado.Data is null)
            {
                var diagnostico = new DatabaseOperationDiagnostics();
                diagnostico.Capture("ConsultarContextosRespuesta", resultado.Cause);
                var fallo = new DatabaseOperationDiagnosticException(diagnostico);
                fallo.Data["CodigoResultadoListado"] = resultado.ErrorCode;
                throw fallo;
            }
            return resultado.Data.ToArray();
        }
        catch (OperationCanceledException) { throw; }
        catch (DatabaseOperationDiagnosticException) { throw; }
        catch (Exception causa)
        {
            var diagnostico = new DatabaseOperationDiagnostics();
            diagnostico.Capture("ConsultarContextosRespuesta", causa);
            throw new DatabaseOperationDiagnosticException(diagnostico);
        }
    }
}
