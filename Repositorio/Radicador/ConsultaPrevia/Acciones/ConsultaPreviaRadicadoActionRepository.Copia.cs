using MiApp.Models.Models.Radicacion.ConsultaPrevia;
using MiApp.Models.Models.Radicacion.PlantillaRadicado;
using MiApp.Models.Models.Radicacion.ResolucionDocumental;
using MiApp.Repository.DataAccess;
using MiApp.Repository.Repositorio.DataAccess;
using System.Text.RegularExpressions;

namespace MiApp.Repository.Repositorio.Radicador.ConsultaPrevia.Acciones;

public sealed partial class ConsultaPreviaRadicadoActionRepository
{
    /// <summary>Lee los valores y referencias de una única identidad acreditada, separando columnas históricas y roles del alta entrante.</summary>
    /// <param name="radicado">Consecutivo normalizado que debe coincidir con índice y fila.</param>
    /// <param name="idPlantilla">Plantilla de origen declarada y contrastada con el resolvedor.</param>
    /// <param name="tipo">Dirección compatible del preview; no representa modalidad de trámite.</param>
    /// <param name="alias">Alias autenticado de configuración, índice, documento y catálogos.</param>
    /// <param name="cancellationToken">Cancelación observada entre consultas del motor sin token.</param>
    /// <returns>Contexto interno de la fila; nulo únicamente cuando falta la referencia en el índice.</returns>
    private async Task<ConsultaPreviaRadicadoReferenciasEspecialesOrigenModel?> ConsultarReferenciasCopiaAsync(
        string radicado, long idPlantilla, string tipo, string alias, CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        var diagnostico = new DatabaseOperationDiagnostics();
        try
        {
            if (_resolvedorDocumental is null)
                throw CrearRechazoReferenciasCopia(diagnostico, MotivoResolucionDocumental.ContextoInvalido);
            var resuelto = await _resolvedorDocumental.ConsultarIdentidadDocumentoRadicacionAsync(
                radicado, alias, diagnostico, cancellationToken: cancellationToken);
            cancellationToken.ThrowIfCancellationRequested();
            if (!resuelto.EsCorrecto)
            {
                diagnostico.ThrowIfFailed();
                if (resuelto.Motivo == MotivoResolucionDocumental.ReferenciaNoEncontrada) return null;
                throw CrearRechazoReferenciasCopia(diagnostico, resuelto.Motivo);
            }
            var identidad = resuelto.Valor!;
            var direccion = tipo.Equals("entrante", StringComparison.OrdinalIgnoreCase)
                ? DireccionPlantillaRadicacion.Entrante : tipo.Equals("saliente", StringComparison.OrdinalIgnoreCase)
                    ? DireccionPlantillaRadicacion.Saliente : (DireccionPlantillaRadicacion)0;
            if (identidad.IdPlantilla != idPlantilla || identidad.IdDocumento <= 0
                || identidad.Direccion != direccion || !string.Equals(identidad.Consecutivo, radicado, StringComparison.Ordinal)
                || !Regex.IsMatch(identidad.Tabla, "^[A-Za-z_][A-Za-z0-9_]{0,99}$", RegexOptions.CultureInvariant))
                throw CrearRechazoReferenciasCopia(diagnostico, MotivoResolucionDocumental.IdentidadInconsistente);

            // RegistroPlantillaBuilder acredita este contrato físico para el alta entrante.
            // Saliente conserva los nombres como sugerencia: no se infiere un mapeo de sus IDs.
            var entrante = identidad.Direccion == DireccionPlantillaRadicacion.Entrante;
            var resultado = await _dapperCrudEngine.GetAllAsync<ConsultaPreviaRadicadoReferenciasEspecialesOrigenModel>(new QueryOptions
            {
                TableName = identidad.Tabla + " AS r",
                RawSelect = string.Join(", ", new[]
                {
                    "r.id_Radicado AS IdRadicado", "r.System_Plantilla_Radicado_id_Plantilla AS IdPlantilla",
                    "r.Consecutivo_Rad AS Radicado", "r.Remitente_Cor AS RemitenteTexto", "r.Destinatario_Cor AS DestinatarioTexto",
                    entrante ? "NULLIF(r.Remit_Dest_Interno_id_Remit_Dest_Int, 0) AS IdTerceroExterno" : "NULL AS IdTerceroExterno",
                    entrante ? "NULLIF(r.Destinatario_Externo_id_Dest_Ext, 0) AS IdRemitenteInterno" : "NULL AS IdRemitenteInterno",
                    entrante ? "(SELECT e.Nombre_Remitente FROM destinatario_externo e WHERE e.id_Dest_Ext = r.Remit_Dest_Interno_id_Remit_Dest_Int) AS NombreTerceroExterno" : "NULL AS NombreTerceroExterno"
                }),
                SubQuery = "WHERE r.id_Radicado = @idDocumento AND r.System_Plantilla_Radicado_id_Plantilla = @idPlantilla AND r.Consecutivo_Rad = @radicado",
                RawParameters = new Dictionary<string, object>
                {
                    ["idDocumento"] = identidad.IdDocumento, ["idPlantilla"] = identidad.IdPlantilla, ["radicado"] = identidad.Consecutivo
                },
                Limit = 2,
                DefaultAlias = alias
            });
            cancellationToken.ThrowIfCancellationRequested();
            if (resultado is null || !resultado.Success)
            {
                diagnostico.Capture("consulta-previa-copia-referencias", resultado?.Cause);
                throw new DatabaseOperationDiagnosticException(diagnostico);
            }
            var filas = resultado.Data?.Take(2).ToArray() ?? [];
            if (filas.Length != 1 || filas[0].IdRadicado != identidad.IdDocumento || filas[0].IdPlantilla != identidad.IdPlantilla
                || !string.Equals(filas[0].Radicado, identidad.Consecutivo, StringComparison.Ordinal))
                throw CrearRechazoReferenciasCopia(diagnostico, MotivoResolucionDocumental.IdentidadInconsistente);
            var fila = filas[0];
            fila.IdentidadDocumental = identidad;
            fila.AliasDa = alias;
            fila.MapeoAcreditado = entrante;
            return fila;
        }
        catch (OperationCanceledException) { throw; }
        catch (DatabaseOperationDiagnosticException) { throw; }
        catch (Exception causa)
        {
            diagnostico.Capture("consulta-previa-copia-referencias", causa);
            throw new DatabaseOperationDiagnosticException(diagnostico);
        }
    }

    /// <summary>Comprueba la existencia del ID externo sin interpretar un fallo técnico como ausencia de persona.</summary>
    /// <param name="idTerceroExterno">Identificador ya atribuido al dominio externo por el documento.</param>
    /// <param name="alias">Alias autenticado del catálogo externo.</param>
    /// <param name="cancellationToken">Cancelación observada antes y después del motor existente.</param>
    /// <returns>Verdadero si existe; falso por éxito sin filas; los fallos conservan causa incluso nula.</returns>
    private async Task<bool> ConsultarExistenciaExternaCopiaAsync(long idTerceroExterno, string alias, CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        var diagnostico = new DatabaseOperationDiagnostics();
        try
        {
            var resultado = await _dapperCrudEngine.GetAllAsync<ConsultaPreviaRadicadoReferenciaExisteRow>(new QueryOptions
            {
                TableName = "destinatario_externo", RawSelect = "1 AS Existe",
                Filters = new Dictionary<string, object> { ["id_Dest_Ext"] = idTerceroExterno },
                Limit = 1, DefaultAlias = alias
            });
            cancellationToken.ThrowIfCancellationRequested();
            if (resultado is null || !resultado.Success)
            {
                diagnostico.Capture("consulta-previa-copia-tercero", resultado?.Cause);
                throw new DatabaseOperationDiagnosticException(diagnostico);
            }
            return resultado.Data?.Any() == true;
        }
        catch (OperationCanceledException) { throw; }
        catch (DatabaseOperationDiagnosticException) { throw; }
        catch (Exception causa)
        {
            diagnostico.Capture("consulta-previa-copia-tercero", causa);
            throw new DatabaseOperationDiagnosticException(diagnostico);
        }
    }

    /// <summary>Conserva un rechazo documental controlado sin sustituir una causa capturada.</summary>
    /// <param name="diagnostico">Portador interno de la operación de copia.</param>
    /// <param name="motivo">Motivo comprobado por resolución o contraste.</param>
    /// <returns>Excepción interna cuyo texto nunca se expone al cliente.</returns>
    private static DatabaseOperationDiagnosticException CrearRechazoReferenciasCopia(DatabaseOperationDiagnostics diagnostico, MotivoResolucionDocumental motivo)
    {
        diagnostico.Capture("consulta-previa-documental-" + motivo, null);
        return new DatabaseOperationDiagnosticException(diagnostico);
    }
}
