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
        var outboxValues = OutboxValues(outbox);
        var reservationValues = IdempotenciaValues(reservation);
        var stateValues = EstadoValues(initialState);
        var now = DateTime.UtcNow;
        outboxValues["created_at"] = now;
        outboxValues["queued_at"] = now;
        reservationValues["created_at"] = now;
        stateValues["created_at"] = now;
        try
        {
            var result = await engine.InsertDispatchAtomicAsync(
                BuildWrite("ra_email_outbox", defaultDbAlias, outboxValues, null),
                BuildWrite("ra_email_idempotencia", defaultDbAlias, reservationValues, null),
                BuildWrite("ra_email_estado", defaultDbAlias, stateValues, null), ct);
            if (result.Success) return Success("RegistrarDespachoAtomico", result.Data.Single(), "Despacho registrado.");
            return Failure<int>(result.ErrorCode == 409 ? "EMAIL_IDEMPOTENCY_DUPLICATE" : "EMAIL_TRANSACTION_FAILED",
                "No fue posible registrar el despacho atomico.", errors: [new EmailRepositoryDiagnostic { Type = "Technical", Code = result.ErrorCode == 409 ? "EMAIL_IDEMPOTENCY_DUPLICATE" : "EMAIL_TRANSACTION_FAILED", Message = "No fue posible registrar el despacho atomico.", UserMessage = "No fue posible registrar el despacho atomico.", Cause = result.Cause, EngineCode = result.ErrorCode, Operation = "RegistrarDespachoAtomicoAsync" }]);
        }
        catch (OperationCanceledException) { throw; }
        catch (Exception exception) { return Failure<int>("EMAIL_TRANSACTION_FAILED", "No fue posible registrar el despacho atomico.", errors: [new EmailRepositoryDiagnostic { Type = "Technical", Code = "EMAIL_TRANSACTION_FAILED", Message = "No fue posible registrar el despacho atomico.", UserMessage = "No fue posible registrar el despacho atomico.", Cause = exception, Operation = "RegistrarDespachoAtomicoAsync" }]); }
    }
}
