using MiApp.Models.Models.Radicacion.ConsultaPrevia;
using MiApp.Models.Models.Radicacion.ResolucionDocumental;
using MiApp.Repository.DataAccess;
using MiApp.Repository.Repositorio.DataAccess;
using System.Text.RegularExpressions;

namespace MiApp.Repository.Repositorio.Radicador.ConsultaPrevia.Acciones;

public sealed partial class ConsultaPreviaRadicadoActionRepository
{
    /// <summary>Resuelve el consecutivo por el componente compartido y proyecta sólo su fila física acreditada.</summary>
    /// <param name="radicado">Consecutivo completo aportado a la acción existente.</param>
    /// <param name="alias">Alias autenticado de la configuración y documento.</param>
    /// <param name="cancellationToken">Cancelación previa y posterior a consultas del motor existente.</param>
    /// <returns>Contexto preparado de identidad/expediente; nulo sólo por ausencia en el índice.</returns>
    private async Task<ConsultaPreviaRadicadoRelacionRadicadoModel?> ConsultarRadicadoAccionAsync(
        string radicado, string alias, CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        var diagnostico = new DatabaseOperationDiagnostics();
        try
        {
            if (_resolvedorDocumental is null)
                throw CrearRechazoIdentidadAccion(diagnostico, MotivoResolucionDocumental.ContextoInvalido);
            var resuelto = await _resolvedorDocumental.ConsultarIdentidadDocumentoRadicacionAsync(
                radicado, alias, diagnostico, cancellationToken: cancellationToken);
            cancellationToken.ThrowIfCancellationRequested();
            if (!resuelto.EsCorrecto)
            {
                diagnostico.ThrowIfFailed();
                if (resuelto.Motivo == MotivoResolucionDocumental.ReferenciaNoEncontrada) return null;
                throw CrearRechazoIdentidadAccion(diagnostico, resuelto.Motivo);
            }

            var identidad = resuelto.Valor!;
            if (identidad.IdPlantilla <= 0 || identidad.IdDocumento <= 0
                || !Regex.IsMatch(identidad.Tabla, "^[A-Za-z_][A-Za-z0-9_]{0,99}$", RegexOptions.CultureInvariant)
                || !string.Equals(identidad.Consecutivo, radicado, StringComparison.OrdinalIgnoreCase))
                throw CrearRechazoIdentidadAccion(diagnostico, MotivoResolucionDocumental.IdentidadInconsistente);
            var consulta = new QueryOptions
            {
                TableName = identidad.Tabla + " AS r",
                RawSelect = string.Join(", ", new[]
                {
                    "1 AS Found", "r.id_Radicado AS IdRadicado",
                    "r.System_Plantilla_Radicado_id_Plantilla AS IdPlantilla",
                    "r.Consecutivo_Rad AS Radicado", "NULLIF(r.id_Expediente, 0) AS IdExpediente",
                    "COALESCE(NULLIF(r.Expediente, ''), CAST(NULLIF(r.id_Expediente, 0) AS CHAR)) AS CodigoExpediente",
                    "r.Tipo_radicado_plantilla AS TipoRadicadoPlantilla"
                }),
                SubQuery = "WHERE r.id_Radicado = @idDocumento AND r.System_Plantilla_Radicado_id_Plantilla = @idPlantilla AND r.Consecutivo_Rad = @radicado",
                RawParameters = new Dictionary<string, object>
                {
                    ["idDocumento"] = identidad.IdDocumento,
                    ["idPlantilla"] = identidad.IdPlantilla,
                    ["radicado"] = identidad.Consecutivo
                },
                Limit = 2,
                DefaultAlias = alias
            };
            var resultado = await _dapperCrudEngine.GetAllAsync<ConsultaPreviaRadicadoRelacionRadicadoModel>(consulta);
            cancellationToken.ThrowIfCancellationRequested();
            if (resultado is null || !resultado.Success)
            {
                diagnostico.Capture("consulta-previa-accion-proyeccion", resultado?.Cause);
                throw new DatabaseOperationDiagnosticException(diagnostico);
            }
            var filas = resultado.Data?.Take(2).ToArray() ?? [];
            if (filas.Length != 1 || filas[0].IdRadicado != identidad.IdDocumento
                || filas[0].IdPlantilla != identidad.IdPlantilla
                || !string.Equals(filas[0].Radicado, identidad.Consecutivo, StringComparison.Ordinal))
                throw CrearRechazoIdentidadAccion(diagnostico, MotivoResolucionDocumental.IdentidadInconsistente);
            filas[0].IdentidadDocumental = identidad;
            filas[0].AliasDa = alias;
            return filas[0];
        }
        catch (OperationCanceledException) { throw; }
        catch (DatabaseOperationDiagnosticException) { throw; }
        catch (Exception causa)
        {
            diagnostico.Capture("consulta-previa-accion-lectura", causa);
            throw new DatabaseOperationDiagnosticException(diagnostico);
        }
    }

    /// <summary>Diferencia rechazos documentales sin sustituir una causa técnica previamente capturada.</summary>
    /// <param name="diagnostico">Portador interno de causa principal y secundarios.</param>
    /// <param name="motivo">Motivo controlado acreditado por la resolución o contraste de fila.</param>
    /// <returns>Excepción interna que nunca se serializa como respuesta pública.</returns>
    private static DatabaseOperationDiagnosticException CrearRechazoIdentidadAccion(
        DatabaseOperationDiagnostics diagnostico, MotivoResolucionDocumental motivo)
    {
        diagnostico.Capture("consulta-previa-accion-documental-" + motivo, null);
        return new DatabaseOperationDiagnosticException(diagnostico);
    }
}
