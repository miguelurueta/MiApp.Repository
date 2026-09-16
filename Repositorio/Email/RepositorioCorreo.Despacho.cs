using MiApp.DTOs.DTOs.Utilidades;
using MiApp.Models.Models.Email;
using MiApp.Repository.DataAccess;
using System.Diagnostics;

namespace MiApp.Repository.Repositorio.Email;

public sealed partial class RepositorioCorreo
{
    public async Task<AppResponses<int>> RegistrarDespachoAtomicoAsync(RaEmailOutbox outbox,
        RaEmailIdempotencia idempotency, RaEmailEstado initialState, string defaultDbAlias,
        CancellationToken cancellationToken = default)
    {
        if (outbox is null || idempotency is null || initialState is null)
            return Failure<int>("EMAIL_REPOSITORY_ENTITY_REQUIRED", "Las entidades del despacho son obligatorias.");
        var keyValidation = ValidateIdempotencyKey(idempotency.IdempotencyKey);
        if (keyValidation is not null) return Failure<int>(keyValidation.Value.Code, keyValidation.Value.Message);
        if (string.IsNullOrWhiteSpace(outbox.MessageId) || outbox.MessageId != idempotency.MessageId
            || outbox.MessageId != initialState.MessageId
            || string.IsNullOrWhiteSpace(outbox.CorrelationId) || outbox.CorrelationId != idempotency.CorrelationId
            || outbox.CorrelationId != initialState.CorrelationId
            || !string.Equals(outbox.IdempotencyKey?.Trim(), idempotency.IdempotencyKey?.Trim(), StringComparison.Ordinal))
            return Failure<int>("EMAIL_DISPATCH_IDENTITY_MISMATCH", "Las identidades del despacho no son consistentes.");
        if (!string.Equals(initialState.EstadoEnvio, "EN_COLA", StringComparison.Ordinal))
            return Failure<int>("EMAIL_INITIAL_STATE_INVALID", "El estado inicial debe ser EN_COLA.");

        var now = DateTime.UtcNow;
        outbox.IdempotencyKey = idempotency.IdempotencyKey!.Trim();
        outbox.CreatedAt = now;
        idempotency.CreatedAt = now;
        initialState.CreatedAt = now;
        var outboxValues = OutboxValues(outbox);
        var idempotencyValues = IdempotenciaValues(idempotency);
        var stateValues = EstadoValues(initialState);
        outboxValues["created_at"] = now;
        idempotencyValues["created_at"] = now;
        stateValues["created_at"] = now;
        idempotencyValues.Remove("id_email_outbox");
        stateValues.Remove("id_email_outbox");

        var validation = ValidateEntity("RegistrarDespachoAtomico", defaultDbAlias, outbox, outboxValues, cancellationToken);
        if (validation is not null) return Failure<int>(validation.Value.Code, validation.Value.Message);
        validation = ValidateEntity("RegistrarDespachoAtomico", defaultDbAlias, idempotency, idempotencyValues, cancellationToken);
        if (validation is not null) return Failure<int>(validation.Value.Code, validation.Value.Message);
        validation = ValidateEntity("RegistrarDespachoAtomico", defaultDbAlias, initialState, stateValues, cancellationToken);
        if (validation is not null) return Failure<int>(validation.Value.Code, validation.Value.Message);
        if (_dapperCrudEngine is not IDapperCrudDispatchTransactionEngine transactionEngine)
            return Failure<int>("EMAIL_TRANSACTION_UNAVAILABLE", "El motor no soporta el registro atomico del despacho.");

        var started = Stopwatch.GetTimestamp();
        using var activity = StartActivity("RegistrarDespachoAtomico", "ra_email_outbox", defaultDbAlias, outboxValues);
        try
        {
            var result = await transactionEngine.InsertDispatchAtomicAsync(
                BuildWrite("ra_email_outbox", defaultDbAlias, outboxValues, null),
                BuildWrite("ra_email_idempotencia", defaultDbAlias, idempotencyValues, null),
                BuildWrite("ra_email_estado", defaultDbAlias, stateValues, null), cancellationToken);
            if (result.Success && result.Data.SingleOrDefault() > 0)
                return Success("RegistrarDespachoAtomico", result.Data.Single(), "Despacho registrado en cola.");
            return result.ErrorCode switch
            {
                409 => Failure<int>("EMAIL_IDEMPOTENCY_DUPLICATE", "La clave de idempotencia ya fue registrada."),
                412 => Failure<int>("EMAIL_SCHEMA_INVALID", "Se requieren tablas InnoDB y un indice UNIQUE completo de idempotencia."),
                _ => Failure<int>("EMAIL_TRANSACTION_FAILED", "No fue posible registrar el despacho de forma atomica.")
            };
        }
        catch (OperationCanceledException) { throw; }
        catch (Exception exception) { return ExceptionFailure("RegistrarDespachoAtomico", exception, started, 0); }
    }
}
