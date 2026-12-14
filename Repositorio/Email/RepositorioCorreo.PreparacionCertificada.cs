using System.ComponentModel.DataAnnotations;
using System.Text.RegularExpressions;
using MiApp.DTOs.DTOs.Utilidades;
using MiApp.Models.Models.Email;
using MiApp.Repository.DataAccess;

namespace MiApp.Repository.Repositorio.Email;

public sealed partial class RepositorioCorreo
{
    /// <summary>Reclama un Outbox certificado y guarda un conjunto inicial ya preparado sin invocar al proveedor.</summary>
    /// <param name="outbox">Instantanea persistida previa a la reclamacion, con remitente y clave de empresa autorizados.</param>
    /// <param name="evidencias">Conjunto proporcionado por el preparador; no define normalizacion ni roles Certimail.</param>
    /// <param name="estadoEsperado">Estado enviable observado; impide recuperar automaticamente ENVIANDO o ENVIO_INCIERTO.</param>
    /// <param name="intentoEsperado">Version observada del Outbox, incrementada una vez si se obtiene la reserva.</param>
    /// <param name="defaultDbAlias">Alias confiable compartido por las dos tablas en la misma transaccion.</param>
    /// <param name="cancellationToken">Cancelacion previa o durante la transaccion local.</param>
    /// <returns>Exito con true al preparar; exito con false si se pierde la reserva; fallo controlado para entradas, conflictos o SQL.</returns>
    public async Task<AppResponses<bool>> PrepararEnvioCertificadoAtomicoAsync(RaEmailOutbox outbox,
        IReadOnlyList<RaEmailEvidenciaCertificada> evidencias, string estadoEsperado, int intentoEsperado,
        string defaultDbAlias, CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        if (!ValidarPreparacionCertificada(outbox, evidencias, estadoEsperado, intentoEsperado, defaultDbAlias))
            return Failure<bool>("EMAIL_CERTIFIED_PREPARATION_INVALID", "La preparacion certificada no es valida.");
        if (_dapperCrudEngine is not IDapperPreparacionCertificada engine)
            return Failure<bool>("EMAIL_CERTIFIED_TRANSACTION_UNAVAILABLE", "La preparacion atomica no esta disponible.");
        try
        {
            var options = BuildWrite("ra_email_outbox", defaultDbAlias, new()
            {
                ["id_email_outbox"] = outbox.IdEmailOutbox, ["estado_envio"] = estadoEsperado,
                ["intento"] = intentoEsperado, ["message_id"] = outbox.MessageId,
                ["correlation_id"] = outbox.CorrelationId, ["from_email"] = outbox.FromEmail,
                ["idempotency_key"] = outbox.IdempotencyKey
            }, null);
            var rows = evidencias.Select(e =>
            {
                var values = EvidenciaValues(e);
                values["created_at"] = DateTime.UtcNow;
                return BuildWrite("ra_email_evidencia_certificada", defaultDbAlias, values, null);
            }).ToArray();
            var result = await engine.PrepararEvidenciasCertificadasAtomicoAsync(options, rows, cancellationToken);
            if (result.Success)
                return Success("PrepararEnvioCertificadoAtomico", result.Data.Single() == 1, "Preparacion local consultada.");
            var code = result.ErrorCode == 409 ? "EMAIL_CERTIFIED_EVIDENCE_CONFLICT"
                : result.ErrorCode == 412 ? "EMAIL_CERTIFIED_SCHEMA_UNSUPPORTED" : "EMAIL_CERTIFIED_PREPARATION_FAILED";
            return Failure<bool>(code, "No se confirmo la preparacion local certificada.", errors:
                [new EmailRepositoryDiagnostic { Type = "Technical", Code = code, Message = "No se confirmo la preparacion local certificada.",
                    UserMessage = "No se confirmo la preparacion local certificada.", Cause = result.Cause,
                    EngineCode = result.ErrorCode, Operation = nameof(PrepararEnvioCertificadoAtomicoAsync) }]);
        }
        catch (OperationCanceledException) { throw; }
        catch (Exception error)
        {
            return Failure<bool>("EMAIL_CERTIFIED_PREPARATION_FAILED", "No se confirmo la preparacion local certificada.", errors:
                [new EmailRepositoryDiagnostic { Type = "Technical", Code = "EMAIL_CERTIFIED_PREPARATION_FAILED",
                    Message = "No se confirmo la preparacion local certificada.", UserMessage = "No se confirmo la preparacion local certificada.",
                    Cause = error, Operation = nameof(PrepararEnvioCertificadoAtomicoAsync) }]);
        }
    }

    /// <summary>Valida coherencia local y ausencia de resultados/documentos ficticios antes de abrir una transaccion.</summary>
    /// <param name="outbox">Instantanea que debe corresponder al estado/intento observados.</param>
    /// <param name="evidencias">Filas iniciales del mismo mensaje y contexto funcional.</param>
    /// <param name="estadoEsperado">Estado previo enviable.</param>
    /// <param name="intentoEsperado">Version previa no negativa y que admite incremento.</param>
    /// <param name="alias">Alias requerido, sin decidir permisos de empresa desde datos libres.</param>
    /// <returns>True para un conjunto coherente; no acredita contrato, normalizacion o autorizacion externa Certimail.</returns>
    private static bool ValidarPreparacionCertificada(RaEmailOutbox outbox,
        IReadOnlyList<RaEmailEvidenciaCertificada> evidencias, string estadoEsperado, int intentoEsperado, string alias)
    {
        if (outbox is null || evidencias is null || evidencias.Count == 0 || string.IsNullOrWhiteSpace(alias)
            || outbox.IdEmailOutbox <= 0 || outbox.Estado != 1 || outbox.ProveedorEnvio != "CERTIMAIL"
            || outbox.TipoEnvio != "CERTIFICADO" || outbox.RequiereCertificado != 1
            || outbox.CantidadAdjuntos != 0 || outbox.HashManifiestoAdjuntos is not null
            || estadoEsperado is not ("EN_COLA" or "PUBLICADO" or "REINTENTO" or "PUBLICANDO")
            || outbox.EstadoEnvio != estadoEsperado || outbox.Intento != intentoEsperado
            || intentoEsperado < 0 || intentoEsperado == int.MaxValue
            || !Validator.TryValidateObject(outbox, new ValidationContext(outbox), [], true)
            || outbox.IdempotencyKey is null
            || !Regex.IsMatch(outbox.IdempotencyKey, @"\Aemail:empresa:[1-9][0-9]*:[0-9A-F]{64}\z"))
            return false;
        return evidencias.All(e => e is not null
            && Validator.TryValidateObject(e, new ValidationContext(e), [], true)
            && e.IdEmailEvidenciaCertificada == 0 && e.IdEmailOutbox == outbox.IdEmailOutbox
            && e.MessageId == outbox.MessageId && e.CorrelationId == outbox.CorrelationId
            && e.CodigoProceso == outbox.CodigoProceso && e.EntidadNegocio == outbox.EntidadNegocio
            && e.IdEntidadNegocio == outbox.IdEntidadNegocio && e.NumeroRadicado == outbox.NumeroRadicado
            && e.CreatedBy == outbox.CreatedBy
            && e.ReferenciaFuncional == outbox.ReferenciaFuncional && e.Estado == 1 && e.EstadoEvidencia == "PENDIENTE"
            && e.CertimailMessageId is null && e.RutaAcusePdf is null && e.RutaCadenaCustodiaXml is null
            && e.HashAcusePdf is null && e.HashCadenaCustodiaXml is null && e.FechaEnvio is null
            && e.FechaEntrega is null && e.FechaApertura is null && e.FechaEstampadoLegal is null
            && e.EstadoTrazaSmtp is null && e.Observacion is null);
    }
}
