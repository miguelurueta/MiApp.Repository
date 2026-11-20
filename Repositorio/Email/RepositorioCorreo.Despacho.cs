using System.ComponentModel.DataAnnotations;
using MiApp.DTOs.DTOs.Utilidades;
using MiApp.Models.Models.Email;
using MiApp.Repository.DataAccess;

namespace MiApp.Repository.Repositorio.Email;

public sealed partial class RepositorioCorreo
{
    /// <summary>Confirma las tres entidades en una sola transaccion. No altera el registro legado de dos entidades.</summary>
    public async Task<AppResponses<int>> RegistrarDespachoAtomicoAsync(RaEmailOutbox outbox,
        RaEmailIdempotencia reservation, RaEmailEstado initialState, string defaultDbAlias, CancellationToken ct = default)
        => await RegistrarDespachoConAdjuntosAtomicoAsync(outbox, reservation, initialState, [], defaultDbAlias, ct);

    public async Task<AppResponses<int>> RegistrarDespachoConAdjuntosAtomicoAsync(RaEmailOutbox outbox,
        RaEmailIdempotencia reservation, RaEmailEstado initialState, IReadOnlyList<RaEmailOutboxAdjunto> attachments,
        string defaultDbAlias, CancellationToken ct = default)
    {
        ct.ThrowIfCancellationRequested();
        if (string.IsNullOrWhiteSpace(defaultDbAlias) || outbox is null || reservation is null || initialState is null)
            return Failure<int>("EMAIL_REQUEST_INVALID", "El despacho requiere tres entidades y un alias valido.");
        foreach (var entity in new object[] { outbox, reservation, initialState })
            if (!Validator.TryValidateObject(entity, new ValidationContext(entity), new List<ValidationResult>(), true))
                return Failure<int>("EMAIL_REQUEST_INVALID", "El despacho contiene valores invalidos.");
        if (ValidateIdempotencyKey(outbox.IdempotencyKey) is not null || reservation.IdempotencyKey != outbox.IdempotencyKey
            || initialState.MessageId != outbox.MessageId || reservation.MessageId != outbox.MessageId
            || initialState.CorrelationId != outbox.CorrelationId || reservation.CorrelationId != outbox.CorrelationId
            || reservation.CodigoProceso != outbox.CodigoProceso || initialState.CodigoProceso != outbox.CodigoProceso
            || reservation.EntidadNegocio != outbox.EntidadNegocio || initialState.EntidadNegocio != outbox.EntidadNegocio
            || reservation.IdEntidadNegocio != outbox.IdEntidadNegocio || initialState.IdEntidadNegocio != outbox.IdEntidadNegocio
            || reservation.NumeroRadicado != outbox.NumeroRadicado || initialState.NumeroRadicado != outbox.NumeroRadicado
            || reservation.ReferenciaFuncional != outbox.ReferenciaFuncional || initialState.ReferenciaFuncional != outbox.ReferenciaFuncional
            || initialState.EstadoEnvio != "EN_COLA" || outbox.EstadoEnvio != "EN_COLA"
            || outbox.IdEmailOutbox != 0 || reservation.IdEmailOutbox is > 0 || initialState.IdEmailOutbox is > 0)
            return Failure<int>("EMAIL_REQUEST_INVALID", "Las entidades del despacho no son consistentes.");
        if (_dapperCrudEngine is not IDapperCrudDispatchTransactionEngine engine)
            return Failure<int>("EMAIL_TRANSACTION_UNAVAILABLE", "La persistencia atomica de despacho no esta disponible.");
        if (attachments is null || attachments.Count != outbox.CantidadAdjuntos || attachments.Count > 100
            || (attachments.Count == 0 ? outbox.HashManifiestoAdjuntos is not null : string.IsNullOrWhiteSpace(outbox.HashManifiestoAdjuntos))
            || attachments.Any(a => a.IdEmailOutbox != 0 || a.IdEmailOutboxAdjunto != 0 || a.Orden <= 0
                || a.TamanoBytes < 0 || !Validator.TryValidateObject(a, new ValidationContext(a), new List<ValidationResult>(), true))
            || attachments.Select(a => a.Orden).Distinct().Count() != attachments.Count)
            return Failure<int>("EMAIL_ATTACHMENT_INVALID", "El manifiesto de adjuntos no es valido.");
        var outboxValues = OutboxValues(outbox);
        if (attachments.Count > 0)
        {
            outboxValues["cantidad_adjuntos"] = outbox.CantidadAdjuntos;
            outboxValues["hash_manifiesto_adjuntos"] = outbox.HashManifiestoAdjuntos;
        }
        var reservationValues = IdempotenciaValues(reservation);
        var stateValues = EstadoValues(initialState);
        var now = DateTime.UtcNow;
        outboxValues["created_at"] = now;
        outboxValues["queued_at"] = now;
        reservationValues["created_at"] = now;
        stateValues["created_at"] = now;
        try
        {
            var result = attachments.Count == 0 ? await engine.InsertDispatchAtomicAsync(
                BuildWrite("ra_email_outbox", defaultDbAlias, outboxValues, null),
                BuildWrite("ra_email_idempotencia", defaultDbAlias, reservationValues, null),
                BuildWrite("ra_email_estado", defaultDbAlias, stateValues, null), ct)
                : await engine.InsertDispatchWithAttachmentsAtomicAsync(
                    BuildWrite("ra_email_outbox", defaultDbAlias, outboxValues, null),
                    BuildWrite("ra_email_idempotencia", defaultDbAlias, reservationValues, null),
                    BuildWrite("ra_email_estado", defaultDbAlias, stateValues, null),
                    attachments.Select(a => BuildWrite("ra_email_outbox_adjunto", defaultDbAlias, AttachmentValues(a), null)).ToArray(), ct);
            if (result.Success) return Success("RegistrarDespachoAtomico", result.Data.Single(), "Despacho registrado.");
            return Failure<int>(result.ErrorCode == 409 ? "EMAIL_IDEMPOTENCY_DUPLICATE" : "EMAIL_TRANSACTION_FAILED",
                "No fue posible registrar el despacho atomico.", errors: [new EmailRepositoryDiagnostic { Type = "Technical", Code = result.ErrorCode == 409 ? "EMAIL_IDEMPOTENCY_DUPLICATE" : "EMAIL_TRANSACTION_FAILED", Message = "No fue posible registrar el despacho atomico.", UserMessage = "No fue posible registrar el despacho atomico.", Cause = result.Cause, EngineCode = result.ErrorCode, Operation = "RegistrarDespachoAtomicoAsync" }]);
        }
        catch (OperationCanceledException) { throw; }
        catch (Exception exception) { return Failure<int>("EMAIL_TRANSACTION_FAILED", "No fue posible registrar el despacho atomico.", errors: [new EmailRepositoryDiagnostic { Type = "Technical", Code = "EMAIL_TRANSACTION_FAILED", Message = "No fue posible registrar el despacho atomico.", UserMessage = "No fue posible registrar el despacho atomico.", Cause = exception, Operation = "RegistrarDespachoAtomicoAsync" }]); }
    }

    public Task<AppResponses<List<RaEmailOutboxAdjunto>>> ObtenerAdjuntosAsync(int idEmailOutbox, string defaultDbAlias, CancellationToken ct = default)
        => idEmailOutbox <= 0
            ? Task.FromResult(Failure<List<RaEmailOutboxAdjunto>>("EMAIL_ATTACHMENT_INVALID", "Referencia de correo invalida."))
            : QueryListAsync<RaEmailOutboxAdjunto>("ObtenerAdjuntos", "ra_email_outbox_adjunto", defaultDbAlias,
                new() { ["id_email_outbox"] = idEmailOutbox }, 1, 200, ct, ["orden ASC"]);

    private static Dictionary<string, object?> AttachmentValues(RaEmailOutboxAdjunto a) => new()
    {
        ["referencia_archivo"] = a.ReferenciaArchivo, ["nombre_archivo"] = a.NombreArchivo,
        ["tipo_contenido"] = a.TipoContenido, ["tamano_bytes"] = a.TamanoBytes, ["hash_sha256"] = a.HashSha256,
        ["orden"] = a.Orden, ["rol_adjunto"] = a.RolAdjunto, ["nombre_gabinete_origen"] = a.NombreGabineteOrigen,
        ["id_documento_origen"] = a.IdDocumentoOrigen, ["version_origen"] = a.VersionOrigen,
        ["created_at"] = DateTime.UtcNow, ["created_by"] = a.CreatedBy
    };
}
