using MiApp.DTOs.DTOs.Utilidades;
using MiApp.Models.Models.Email;
using System.ComponentModel.DataAnnotations;
using System.Diagnostics;

namespace MiApp.Repository.Repositorio.Email;

public sealed partial class RepositorioCorreo
{
    /// <summary>Registers one pending email and its permanent idempotency key atomically.</summary>
    public async Task<AppResponses<int>> RegistrarEnvioAtomicoAsync(RaEmailOutbox entity, string defaultDbAlias,
        CancellationToken cancellationToken = default)
    {
        if (entity is null) return Failure<int>("EMAIL_REPOSITORY_ENTITY_REQUIRED", "La entidad es obligatoria.");
        var keyValidation = ValidateIdempotencyKey(entity.IdempotencyKey);
        if (keyValidation is not null) return Failure<int>(keyValidation.Value.Code, keyValidation.Value.Message);
        var values = OutboxValues(entity);
        values["idempotency_key"] = entity.IdempotencyKey!.Trim();
        var validation = ValidateEntity("RegistrarEnvioAtomico", defaultDbAlias, entity, values, cancellationToken);
        if (validation is not null) return Failure<int>(validation.Value.Code, validation.Value.Message);
        // Validate the normalized key separately; validate all other persistence constraints here.
        var errors = new List<ValidationResult>();
        Validator.TryValidateObject(entity, new ValidationContext(entity), errors, true);
        if (errors.Any(e => !e.MemberNames.Contains(nameof(entity.IdempotencyKey))))
            return Failure<int>("EMAIL_REQUEST_INVALID", "El correo contiene campos obligatorios o longitudes invalidas.");
        var idempotency = new RaEmailIdempotencia
        {
            IdempotencyKey = entity.IdempotencyKey.Trim(), MessageId = entity.MessageId,
            CorrelationId = entity.CorrelationId, CodigoProceso = entity.CodigoProceso,
            EntidadNegocio = entity.EntidadNegocio, IdEntidadNegocio = entity.IdEntidadNegocio,
            NumeroRadicado = entity.NumeroRadicado, ReferenciaFuncional = entity.ReferenciaFuncional,
            Estado = 1, CreatedBy = entity.CreatedBy
        };
        var started = Stopwatch.GetTimestamp();
        using var activity = StartActivity("RegistrarEnvioAtomico", "ra_email_outbox", defaultDbAlias, values);
        try
        {
            var result = await _dapperCrudEngine.InsertRelatedAtomicAsync(
                BuildWrite("ra_email_outbox", defaultDbAlias, values, null),
                BuildWrite("ra_email_idempotencia", defaultDbAlias, IdempotenciaValues(idempotency), null),
                "id_email_outbox", "id_email_outbox", "idempotency_key", cancellationToken);
            if (result.Success) return Success("RegistrarEnvioAtomico", result.Data.Single(), "Correo registrado en cola.");
            return result.ErrorCode switch
            {
                409 => Failure<int>("EMAIL_IDEMPOTENCY_DUPLICATE", "La clave de idempotencia ya fue registrada."),
                412 => Failure<int>("EMAIL_SCHEMA_INVALID", "Se requieren tablas InnoDB y un indice UNIQUE completo de idempotencia."),
                _ => Failure<int>("EMAIL_TRANSACTION_FAILED", "No fue posible registrar el correo de forma atomica.")
            };
        }
        catch (OperationCanceledException) { throw; }
        catch (Exception exception) { return ExceptionFailure("RegistrarEnvioAtomico", exception, started, 0); }
    }

    /// <summary>Returns the original email, including inactive records, without creating a new one.</summary>
    public async Task<AppResponses<RaEmailOutbox?>> ObtenerEnvioPorIdempotenciaAsync(string idempotencyKey,
        string defaultDbAlias, CancellationToken cancellationToken = default)
    {
        var reserved = await ObtenerIdempotenciaAsync(idempotencyKey, defaultDbAlias, cancellationToken);
        if (!reserved.success) return Failure<RaEmailOutbox?>("EMAIL_IDEMPOTENCY_QUERY_FAILED", reserved.message, meta: reserved.meta, errors: reserved.errors);
        if (reserved.data is null) return Success<RaEmailOutbox?>("ObtenerEnvioPorIdempotencia", null, "Clave disponible.");
        if (reserved.data.IdEmailOutbox is not > 0)
            return Failure<RaEmailOutbox?>("EMAIL_IDEMPOTENCY_ORPHAN", "La clave esta reservada pero no tiene un envio asociado.");
        var result = await QuerySingleAsync<RaEmailOutbox>("ObtenerEnvioPorIdempotencia", "ra_email_outbox", defaultDbAlias,
            new Dictionary<string, object?> { ["id_email_outbox"] = reserved.data.IdEmailOutbox }, cancellationToken);
        if (!result.success) return result;
        if (result.data is null || result.data.MessageId != reserved.data.MessageId)
            return Failure<RaEmailOutbox?>("EMAIL_IDEMPOTENCY_ORPHAN", "No se encontro el envio original de la clave reservada.");
        return result;
    }
}
