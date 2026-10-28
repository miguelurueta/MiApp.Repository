using MiApp.DTOs.DTOs.Utilidades;
using MiApp.Models.Models.Email;
namespace MiApp.Repository.Repositorio.Email;
public sealed partial class RepositorioCorreo
{
    public Task<AppResponses<bool>> ActualizarEstadoOutboxCondicionalAsync(RaEmailOutbox entity, string estadoEsperado,
        int intentoEsperado, string defaultDbAlias, CancellationToken cancellationToken = default)
    {
        if (entity.IdEmailOutbox <= 0 || string.IsNullOrWhiteSpace(estadoEsperado) || intentoEsperado < 0)
            return Task.FromResult(Failure<bool>("EMAIL_OUTBOX_CLAIM_INVALID", "La reserva de publicacion no es valida."));
        return UpdateAsync("ActualizarEstadoOutboxCondicional", "ra_email_outbox", defaultDbAlias,
            new Dictionary<string, object?> { ["id_email_outbox"] = entity.IdEmailOutbox, ["estado"] = 1,
                ["estado_envio"] = estadoEsperado, ["intento"] = intentoEsperado },
            OutboxStatusValues(entity), cancellationToken);
    }

    public async Task<AppResponses<List<RaEmailOutbox>>> ObtenerOutboxPendientePublicacionAsync(int pageSize, string defaultDbAlias, CancellationToken cancellationToken = default)
    {
        if (pageSize <= 0) return Failure<List<RaEmailOutbox>>("EMAIL_OUTBOX_PAGE_INVALID", "El tamaño de recuperación no es válido.");
        var all = new List<RaEmailOutbox>();
        foreach (var state in new[] { "EN_COLA", "REINTENTO", "PUBLICANDO", "ENVIANDO" })
        {
            var result = await QueryListAsync<RaEmailOutbox>("ObtenerOutboxPendientePublicacion", "ra_email_outbox", defaultDbAlias,
                new Dictionary<string, object?> { ["estado"] = 1, ["estado_envio"] = state }, 1, pageSize, cancellationToken, new[] { "created_at ASC" });
            if (!result.success) return result;
            if (result.data is not null) all.AddRange(result.data);
        }
        return new AppResponses<List<RaEmailOutbox>> { success = true, data = all.OrderBy(x => x.CreatedAt).Take(pageSize).ToList(), message = "Outbox pendiente consultado." };
    }
}