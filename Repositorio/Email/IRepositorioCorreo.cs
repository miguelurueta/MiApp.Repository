using MiApp.DTOs.DTOs.Utilidades;
using MiApp.Models.Models.Email;

namespace MiApp.Repository.Repositorio.Email;

public interface IRepositorioCorreo
{
    Task<AppResponses<List<RaEmailOutboxAdjunto>>> ObtenerAdjuntosAsync(int idEmailOutbox, string defaultDbAlias, CancellationToken ct = default)
        => Task.FromResult(new AppResponses<List<RaEmailOutboxAdjunto>> { success = false, data = [], message = "EMAIL_ATTACHMENTS_UNAVAILABLE" });
    Task<AppResponses<int>> RegistrarDespachoConAdjuntosAtomicoAsync(RaEmailOutbox outbox, RaEmailIdempotencia reservation,
        RaEmailEstado initialState, IReadOnlyList<RaEmailOutboxAdjunto> attachments, string defaultDbAlias, CancellationToken ct = default)
        => Task.FromResult(new AppResponses<int> { success = false, message = "EMAIL_ATTACHMENTS_UNAVAILABLE" });
    Task<AppResponses<List<RaEmailConfiguracionEmpresa>>> ObtenerRemitentesEmpresaAsync(int idEmpresa, string? fromEmail, string defaultDbAlias, CancellationToken ct = default);
    Task<AppResponses<int>> RegistrarDespachoAtomicoAsync(RaEmailOutbox outbox, RaEmailIdempotencia reservation, RaEmailEstado initialState, string defaultDbAlias, CancellationToken ct = default);
    Task<AppResponses<int>> RegistrarEnvioAtomicoAsync(RaEmailOutbox entity, string defaultDbAlias, CancellationToken cancellationToken = default);
    Task<AppResponses<RaEmailOutbox?>> ObtenerEnvioPorIdempotenciaAsync(string idempotencyKey, string defaultDbAlias, CancellationToken cancellationToken = default);
    Task<AppResponses<RaEmailProceso?>> ObtenerProcesoAsync(string codigoProceso, string defaultDbAlias, CancellationToken cancellationToken = default);
    Task<AppResponses<RaEmailProveedor?>> ObtenerProveedorAsync(string codigoProveedor, string defaultDbAlias, CancellationToken cancellationToken = default);
    Task<AppResponses<RaEmailTipoEnvio?>> ObtenerTipoEnvioAsync(string codigoTipoEnvio, string defaultDbAlias, CancellationToken cancellationToken = default);
    Task<AppResponses<RaEmailEstadoCatalogo?>> ObtenerEstadoCatalogoAsync(string codigoEstado, string defaultDbAlias, CancellationToken cancellationToken = default);

    Task<AppResponses<bool>> ExisteIdempotenciaAsync(string idempotencyKey, string defaultDbAlias, CancellationToken cancellationToken = default);
    Task<AppResponses<RaEmailIdempotencia?>> ObtenerIdempotenciaAsync(string idempotencyKey, string defaultDbAlias, CancellationToken cancellationToken = default);

    Task<AppResponses<int>> RegistrarOutboxAsync(RaEmailOutbox entity, string defaultDbAlias, CancellationToken cancellationToken = default);
    Task<AppResponses<int>> RegistrarIdempotenciaAsync(RaEmailIdempotencia entity, string defaultDbAlias, CancellationToken cancellationToken = default);
    Task<AppResponses<int>> RegistrarEstadoAsync(RaEmailEstado entity, string defaultDbAlias, CancellationToken cancellationToken = default);
    Task<AppResponses<bool>> ActualizarEstadoOutboxAsync(RaEmailOutbox entity, string defaultDbAlias, CancellationToken cancellationToken = default);

    Task<AppResponses<int>> RegistrarDlqAsync(RaEmailDlq entity, string defaultDbAlias, CancellationToken cancellationToken = default);
    Task<AppResponses<RaEmailDlq?>> ObtenerDlqPorIdAsync(int idEmailDlq, string defaultDbAlias, CancellationToken cancellationToken = default);
    Task<AppResponses<List<RaEmailDlq>>> ListarDlqPendientesAsync(string? codigoProceso, int page, int pageSize, string defaultDbAlias, CancellationToken cancellationToken = default);
    Task<AppResponses<bool>> MarcarDlqReprocesadoAsync(RaEmailDlq entity, string defaultDbAlias, CancellationToken cancellationToken = default);

    Task<AppResponses<int>> RegistrarEvidenciaCertificadaAsync(RaEmailEvidenciaCertificada entity, string defaultDbAlias, CancellationToken cancellationToken = default);
    Task<AppResponses<bool>> ActualizarEvidenciaCertificadaAsync(RaEmailEvidenciaCertificada entity, string defaultDbAlias, CancellationToken cancellationToken = default);

    Task<AppResponses<RaEmailOutbox?>> ObtenerOutboxPorMessageIdAsync(string messageId, string defaultDbAlias, CancellationToken cancellationToken = default);
    Task<AppResponses<RaEmailOutbox?>> ObtenerOutboxPorIdAsync(int idEmailOutbox, string defaultDbAlias, CancellationToken cancellationToken = default);
    Task<AppResponses<bool>> ActualizarEstadoOutboxCondicionalAsync(RaEmailOutbox entity, string estadoEsperado, int intentoEsperado, string defaultDbAlias, CancellationToken cancellationToken = default);

    Task<AppResponses<List<RaEmailOutbox>>> ObtenerOutboxPendientePublicacionAsync(int pageSize, string defaultDbAlias, CancellationToken cancellationToken = default);
    Task<AppResponses<List<RaEmailOutbox>>> ObtenerOutboxPorRadicadoAsync(string numeroRadicado, int page, int pageSize, string defaultDbAlias, CancellationToken cancellationToken = default);
    Task<AppResponses<List<RaEmailOutbox>>> ObtenerOutboxPorEntidadAsync(string codigoProceso, string entidadNegocio, string idEntidadNegocio, int page, int pageSize, string defaultDbAlias, CancellationToken cancellationToken = default);
    Task<AppResponses<List<RaEmailOutbox>>> ObtenerOutboxPorCorrelationIdAsync(string correlationId, int page, int pageSize, string defaultDbAlias, CancellationToken cancellationToken = default);
    Task<AppResponses<List<RaEmailOutbox>>> ObtenerOutboxPorReferenciaFuncionalAsync(string referenciaFuncional, int page, int pageSize, string defaultDbAlias, CancellationToken cancellationToken = default);

    Task<AppResponses<List<RaEmailEstado>>> ObtenerEstadosPorRadicadoAsync(string numeroRadicado, int page, int pageSize, string defaultDbAlias, CancellationToken cancellationToken = default);
    Task<AppResponses<List<RaEmailEstado>>> ObtenerEstadosPorMessageIdAsync(string messageId, string defaultDbAlias, CancellationToken cancellationToken = default);
    Task<AppResponses<List<RaEmailEstado>>> ObtenerEstadosPorEntidadAsync(string codigoProceso, string entidadNegocio, string idEntidadNegocio, int page, int pageSize, string defaultDbAlias, CancellationToken cancellationToken = default);

    Task<AppResponses<List<RaEmailEvidenciaCertificada>>> ObtenerEvidenciasPorRadicadoAsync(string numeroRadicado, int page, int pageSize, string defaultDbAlias, CancellationToken cancellationToken = default);
    Task<AppResponses<List<RaEmailEvidenciaCertificada>>> ObtenerEvidenciasPorMessageIdAsync(string messageId, string defaultDbAlias, CancellationToken cancellationToken = default);
    Task<AppResponses<List<RaEmailDlq>>> ObtenerDlqPorRadicadoAsync(string numeroRadicado, int page, int pageSize, string defaultDbAlias, CancellationToken cancellationToken = default);
}
