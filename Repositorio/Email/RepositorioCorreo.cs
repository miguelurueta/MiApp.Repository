using MiApp.DTOs.DTOs.Errors;
using MiApp.DTOs.DTOs.Utilidades;
using MiApp.Models.Models.Email;
using MiApp.Repository.DataAccess;
using Microsoft.Extensions.Logging;
using System.Diagnostics;

namespace MiApp.Repository.Repositorio.Email;

public sealed partial class RepositorioCorreo : IRepositorioCorreo
{
    private const int MaxPageSize = 200;
    private static readonly ActivitySource ActivitySource = new("MiApp.Email.Repository");

    private readonly IDapperCrudEngine _dapperCrudEngine;
    private readonly ILogger<RepositorioCorreo> _logger;

    public RepositorioCorreo(IDapperCrudEngine dapperCrudEngine, ILogger<RepositorioCorreo> logger)
    {
        _dapperCrudEngine = dapperCrudEngine;
        _logger = logger;
    }
    /// <summary>
    /// Valida si el proceso solicitado por el servicio o controlador se encuentra activo con lo que trae el codigo del proceso 'codigoProceso'
    /// </summary>
    /// <param name="codigoProceso">codigo del proceso</param>
    /// <Nombre> Melissa Urueta </nombre>
    /// <Fecha> 20/06/26 </fecha>
    /// <param name="defaultDbAlias">alias de la base de datos</param>
    /// <param name="cancellationToken">token para cancelar la operacion</param>
    /// <returns></returns>
    public Task<AppResponses<RaEmailProceso?>> ObtenerProcesoAsync(string codigoProceso, string defaultDbAlias, CancellationToken cancellationToken = default)
        => QuerySingleAsync<RaEmailProceso>("ObtenerProceso", "ra_email_proceso", defaultDbAlias, new Dictionary<string, object?> { ["codigo"] = codigoProceso, ["estado"] = 1 }, cancellationToken);

    /// <summary>
    /// busca en ra_email_proveedor un proveedo activo con 'codigo' y confirma el estado 1 en 'estado'
    /// </summary>
    /// <Nombre> Melissa Urueta </nombre>
    /// <Fecha> 20/06/26 </fecha>
    /// <param name="codigoProceso">codigo del proceso</param>
    /// <param name="defaultDbAlias">alias de la base de datos</param>
    /// <param name="cancellationToken">token para cancelar la operacion</param>
    /// <returns></returns>

    public Task<AppResponses<RaEmailProveedor?>> ObtenerProveedorAsync(string codigoProveedor, string defaultDbAlias, CancellationToken cancellationToken = default)
        => QuerySingleAsync<RaEmailProveedor>("ObtenerProveedor", "ra_email_proveedor", defaultDbAlias, new Dictionary<string, object?> { ["codigo"] = codigoProveedor, ["estado"] = 1 }, cancellationToken);

    /// <summary>
    /// Obtiene la configuracion de un proveedor de correo activo mediante su codigo
    /// </summary>
    /// <Nombre> Melissa Urueta </nombre>
    /// <Fecha> 04/08/26 </fecha>
    /// <param name="codigoProceso">codigo del proceso</param>
    /// <param name="defaultDbAlias">alias de la base de datos</param>
    /// <param name="cancellationToken">token para cancelar la operacion</param>
    /// <returns></returns>
    public Task<AppResponses<RaEmailTipoEnvio?>> ObtenerTipoEnvioAsync(string codigoTipoEnvio, string defaultDbAlias, CancellationToken cancellationToken = default)
        => QuerySingleAsync<RaEmailTipoEnvio>("ObtenerTipoEnvio", "ra_email_tipo_envio", defaultDbAlias, new Dictionary<string, object?> { ["codigo"] = codigoTipoEnvio, ["estado"] = 1 }, cancellationToken);

    /// <summary>
    /// Obtiene la configuracion de un proveedor de correo activo mediante su codigo
    /// </summary>
    /// <Nombre> Melissa Urueta </nombre>
    /// <Fecha> 31/07/26 </fecha>
    /// <param name="codigoProceso">codigo del proceso</param>
    /// <param name="defaultDbAlias">alias de la base de datos</param>
    /// <param name="cancellationToken">token para cancelar la operacion</param>
    /// <returns></returns>
    public Task<AppResponses<RaEmailEstadoCatalogo?>> ObtenerEstadoCatalogoAsync(string codigoEstado, string defaultDbAlias, CancellationToken cancellationToken = default)
        => QuerySingleAsync<RaEmailEstadoCatalogo>("ObtenerEstadoCatalogo", "ra_email_estado_catalogo", defaultDbAlias, new Dictionary<string, object?> { ["codigo"] = codigoEstado, ["estado"] = 1 }, cancellationToken);
    /// <summary>
    /// Valida si el envio de correo ya esta asociado a un registro de indempotencia
    /// </summary>
    /// <Nombre> Melissa Urueta </nombre>
    /// <Fecha> 05/09/26 </fecha>
    /// <param name="idempotencyKey"></param>
    /// <param name="defaultDbAlias"></param>
    /// <param name="cancellationToken"></param>
    /// <returns></returns>
    public async Task<AppResponses<bool>> ExisteIdempotenciaAsync(string idempotencyKey, string defaultDbAlias, CancellationToken cancellationToken = default)
    {
        var response = await ObtenerIdempotenciaAsync(idempotencyKey, defaultDbAlias, cancellationToken);
        return response.success
            ? Success("ExisteIdempotencia", response.data is not null, "Consulta de idempotencia ejecutada.", response.meta)
            : Failure<bool>("EMAIL_REPOSITORY_IDEMPOTENCY_QUERY_FAILED", response.message, false, response.meta, response.errors);
    }
    /// <summary>
    ///  si  se encuentra el registro de indempotencia en la consulta de la  funcion ExisteIdempotenciaAsync por algun motivo que se requiera intentar el reenvio
    ///  del correo se hace sobre la misma llave de indempotencia
    /// </summary>
    /// <Nombre> Melissa Urueta </nombre>
    /// <Fecha> 05/09/26 </fecha>
    /// <param name="idempotencyKey"></param>
    /// <param name="defaultDbAlias"></param>
    /// <param name="cancellationToken"></param>
    /// <returns></returns>
    public Task<AppResponses<RaEmailIdempotencia?>> ObtenerIdempotenciaAsync(string idempotencyKey, string defaultDbAlias, CancellationToken cancellationToken = default)
    {
        var validation = ValidateIdempotencyKey(idempotencyKey);
        if (validation is not null)
            return Task.FromResult(Failure<RaEmailIdempotencia?>(validation.Value.Code, validation.Value.Message));

        return QuerySingleAsync<RaEmailIdempotencia>("ObtenerIdempotencia", "ra_email_idempotencia", defaultDbAlias,
            new Dictionary<string, object?> { ["idempotency_key"] = idempotencyKey.Trim() }, cancellationToken);
    }
    /// <summary>
    /// Guarda la informacion del correo electronico y toda la informacion que lo compone para hacer seguimiento
    /// </summary>
    /// <Nombre> Melissa Urueta </nombre>
    /// <Fecha> 05/09/26 </fecha>
    /// <param name="entity"></param>
    /// <param name="defaultDbAlias"></param>
    /// <param name="cancellationToken"></param>
    /// <returns></returns>
    public Task<AppResponses<int>> RegistrarOutboxAsync(RaEmailOutbox entity, string defaultDbAlias, CancellationToken cancellationToken = default)
    {
        if (entity is null)
            return Task.FromResult(Failure<int>("EMAIL_REPOSITORY_ENTITY_REQUIRED", "La entidad es obligatoria.", 0));

        var validation = ValidateIdempotencyKey(entity.IdempotencyKey);
        if (validation is not null)
            return Task.FromResult(Failure<int>(validation.Value.Code, validation.Value.Message, 0));

        var values = OutboxValues(entity);
        values["idempotency_key"] = entity.IdempotencyKey.Trim();
        return InsertAsync("RegistrarOutbox", "ra_email_outbox", defaultDbAlias, entity, values, "id_email_outbox", cancellationToken);
    }
    /// <summary>
    /// Guarda la clave que permite identificar una solicitud ya registrada y evitar duplicados.
    /// </summary>
    /// <Nombre> Melissa Urueta </nombre>
    /// <Fecha> 05/09/26 </fecha>
    /// <param name="entity"></param>
    /// <param name="defaultDbAlias"></param>
    /// <param name="cancellationToken"></param>
    /// <returns></returns>
    public Task<AppResponses<int>> RegistrarIdempotenciaAsync(RaEmailIdempotencia entity, string defaultDbAlias, CancellationToken cancellationToken = default)
    {
        if (entity is null)
            return Task.FromResult(Failure<int>("EMAIL_REPOSITORY_ENTITY_REQUIRED", "La entidad es obligatoria.", 0));

        var validation = ValidateIdempotencyKey(entity.IdempotencyKey);
        if (validation is not null)
            return Task.FromResult(Failure<int>(validation.Value.Code, validation.Value.Message, 0));

        var values = IdempotenciaValues(entity);
        values["idempotency_key"] = entity.IdempotencyKey.Trim();
        return InsertAsync("RegistrarIdempotencia", "ra_email_idempotencia", defaultDbAlias, entity, values, "id_email_idempotencia", cancellationToken);
    }
    /// <summary>
    /// Guarda un evento en el historial del correo, por ejemplo, un cambio de estado.
    /// </summary>
    /// <Nombre> Melissa Urueta </nombre>
    /// <Fecha> 05/09/26 </fecha>
    /// <param name="entity"></param>
    /// <param name="defaultDbAlias"></param>
    /// <param name="cancellationToken"></param>
    /// <returns></returns>
    public Task<AppResponses<int>> RegistrarEstadoAsync(RaEmailEstado entity, string defaultDbAlias, CancellationToken cancellationToken = default)
        => InsertAsync("RegistrarEstado", "ra_email_estado", defaultDbAlias, entity, EstadoValues(entity), "id_email_estado", cancellationToken);
    /// <summary>
    /// Actualiza el estado actual del correo, sus intentos, fechas y errores.
    /// </summary>
    /// <Nombre> Melissa Urueta </nombre>
    /// <Fecha> 05/09/26 </fecha>
    /// <param name="entity"></param>
    /// <param name="defaultDbAlias"></param>
    /// <param name="cancellationToken"></param>
    /// <returns></returns>
    public Task<AppResponses<bool>> ActualizarEstadoOutboxAsync(RaEmailOutbox entity, string defaultDbAlias, CancellationToken cancellationToken = default)
        => UpdateAsync("ActualizarEstadoOutbox", "ra_email_outbox", defaultDbAlias, new Dictionary<string, object?> { ["id_email_outbox"] = entity.IdEmailOutbox }, OutboxStatusValues(entity), cancellationToken);
    /// <summary>
    /// Registra un correo fallido para revisarlo o reprocesarlo después.
    /// </summary>
    /// <Nombre> Melissa Urueta </nombre>
    /// <Fecha> 05/09/26 </fecha>
    /// <param name="entity"></param>
    /// <param name="defaultDbAlias"></param>
    /// <param name="cancellationToken"></param>
    /// <returns></returns>
    public Task<AppResponses<int>> RegistrarDlqAsync(RaEmailDlq entity, string defaultDbAlias, CancellationToken cancellationToken = default)
        => InsertAsync("RegistrarDlq", "ra_email_dlq", defaultDbAlias, entity, DlqValues(entity), "id_email_dlq", cancellationToken);
    /// <summary>
    /// Busca un registro de correo fallido por su identificador.
    /// </summary>
    /// <Nombre> Melissa Urueta </nombre>
    /// <Fecha> 05/09/26 </fecha>
    /// <param name="idEmailDlq"></param>
    /// <param name="defaultDbAlias"></param>
    /// <param name="cancellationToken"></param>
    /// <returns></returns>
    public Task<AppResponses<RaEmailDlq?>> ObtenerDlqPorIdAsync(int idEmailDlq, string defaultDbAlias, CancellationToken cancellationToken = default)
        => QuerySingleAsync<RaEmailDlq>("ObtenerDlqPorId", "ra_email_dlq", defaultDbAlias, new Dictionary<string, object?> { ["id_email_dlq"] = idEmailDlq, ["estado"] = 1 }, cancellationToken);
    /// <summary>
    /// Lista los correos fallidos pendientes de reprocesar.
    /// </summary>
    /// <Nombre> Melissa Urueta </nombre>
    /// <Fecha> 05/09/26 </fecha>
    /// <param name="codigoProceso"></param>
    /// <param name="page"></param>
    /// <param name="pageSize"></param>
    /// <param name="defaultDbAlias"></param>
    /// <param name="cancellationToken"></param>
    /// <returns></returns>
    public Task<AppResponses<List<RaEmailDlq>>> ListarDlqPendientesAsync(string? codigoProceso, int page, int pageSize, string defaultDbAlias, CancellationToken cancellationToken = default)
    {
        var filters = new Dictionary<string, object?> { ["reprocesado"] = 0, ["estado"] = 1 };
        if (!string.IsNullOrWhiteSpace(codigoProceso)) filters["codigo_proceso"] = codigoProceso;
        return QueryListAsync<RaEmailDlq>("ListarDlqPendientes", "ra_email_dlq", defaultDbAlias, filters, page, pageSize, cancellationToken, new[] { "fallido_at DESC" });
    }
    /// <summary>
    ///  Marca un registro fallido como reprocesado.
    /// </summary>
    /// <Nombre> Melissa Urueta </nombre>
    /// <Fecha> 05/09/26 </fecha>
    /// <param name="entity"></param>
    /// <param name="defaultDbAlias"></param>
    /// <param name="cancellationToken"></param>
    /// <returns></returns>
    public Task<AppResponses<bool>> MarcarDlqReprocesadoAsync(RaEmailDlq entity, string defaultDbAlias, CancellationToken cancellationToken = default)
        => UpdateAsync("MarcarDlqReprocesado", "ra_email_dlq", defaultDbAlias, new Dictionary<string, object?> { ["id_email_dlq"] = entity.IdEmailDlq }, DlqReprocesadoValues(entity), cancellationToken);
    /// <summary>
    /// Guarda la evidencia asociada a un envío certificado.
    /// </summary>
    /// <Nombre> Melissa Urueta </nombre>
    /// <Fecha> 05/09/26 </fecha>
    /// <param name="entity"></param>
    /// <param name="defaultDbAlias"></param>
    /// <param name="cancellationToken"></param>
    /// <returns></returns>
    public Task<AppResponses<int>> RegistrarEvidenciaCertificadaAsync(RaEmailEvidenciaCertificada entity, string defaultDbAlias, CancellationToken cancellationToken = default)
        => InsertAsync("RegistrarEvidenciaCertificada", "ra_email_evidencia_certificada", defaultDbAlias, entity, EvidenciaValues(entity), "id_email_evidencia_certificada", cancellationToken);
    /// <summary>
    /// Actualiza esa evidencia, Guarda los datos recibidos de una constancia de entrega del correo del radicado
    /// </summary>
    /// <Nombre> Melissa Urueta </nombre>
    /// <Fecha> 05/09/26 </fecha>
    /// <param name="entity"></param>
    /// <param name="defaultDbAlias"></param>
    /// <param name="cancellationToken"></param>
    /// <returns></returns>
    public Task<AppResponses<bool>> ActualizarEvidenciaCertificadaAsync(RaEmailEvidenciaCertificada entity, string defaultDbAlias, CancellationToken cancellationToken = default)
        => UpdateAsync("ActualizarEvidenciaCertificada", "ra_email_evidencia_certificada", defaultDbAlias, new Dictionary<string, object?> { ["id_email_evidencia_certificada"] = entity.IdEmailEvidenciaCertificada }, EvidenciaUpdateValues(entity), cancellationToken);
    /// <summary>
    ///  Busca un correo por su identificador de mensaje
    /// </summary>
    /// <Nombre> Melissa Urueta </nombre>
    /// <Fecha> 05/09/26 </fecha>
    /// <param name="messageId"></param>
    /// <param name="defaultDbAlias"></param>
    /// <param name="cancellationToken"></param>
    /// <returns></returns>
    public Task<AppResponses<RaEmailOutbox?>> ObtenerOutboxPorMessageIdAsync(string messageId, string defaultDbAlias, CancellationToken cancellationToken = default)
        => QuerySingleAsync<RaEmailOutbox>("ObtenerOutboxPorMessageId", "ra_email_outbox", defaultDbAlias, new Dictionary<string, object?> { ["message_id"] = messageId, ["estado"] = 1 }, cancellationToken);
    /// <summary>
    /// Busca un correo por su identificador numérico en la base de datos
    /// </summary>
    /// <Nombre> Melissa Urueta </nombre>
    /// <Fecha> 05/09/26 </fecha>
    /// <param name="idEmailOutbox"></param>
    /// <param name="defaultDbAlias"></param>
    /// <param name="cancellationToken"></param>
    /// <returns></returns>
    public Task<AppResponses<RaEmailOutbox?>> ObtenerOutboxPorIdAsync(int idEmailOutbox, string defaultDbAlias, CancellationToken cancellationToken = default)
        => QuerySingleAsync<RaEmailOutbox>("ObtenerOutboxPorId", "ra_email_outbox", defaultDbAlias, new Dictionary<string, object?> { ["id_email_outbox"] = idEmailOutbox, ["estado"] = 1 }, cancellationToken);
    /// <summary>
    ///  Lista los correos asociados a un radicado, por ejemplo, todas las notificaciones del radicado
    /// </summary>
    /// <Nombre> Melissa Urueta </nombre>
    /// <Fecha> 05/09/26 </fecha>
    /// <param name="numeroRadicado"></param>
    /// <param name="page"></param>
    /// <param name="pageSize"></param>
    /// <param name="defaultDbAlias"></param>
    /// <param name="cancellationToken"></param>
    /// <returns></returns>
    public Task<AppResponses<List<RaEmailOutbox>>> ObtenerOutboxPorRadicadoAsync(string numeroRadicado, int page, int pageSize, string defaultDbAlias, CancellationToken cancellationToken = default)
        => QueryListAsync<RaEmailOutbox>("ObtenerOutboxPorRadicado", "ra_email_outbox", defaultDbAlias, new Dictionary<string, object?> { ["numero_radicado"] = numeroRadicado, ["estado"] = 1 }, page, pageSize, cancellationToken, new[] { "created_at DESC" });
    /// <summary>
    /// Lista los correos que coinciden con un proceso, un tipo de entidad y su identificador. Ejemplo: proceso «Notificación», entidad «Solicitud», registro 500.
    /// </summary>
    /// <Nombre> Melissa Urueta </nombre>
    /// <Fecha> 05/09/26 </fecha>
    /// <param name="codigoProceso"></param>
    /// <param name="entidadNegocio"></param>
    /// <param name="idEntidadNegocio"></param>
    /// <param name="page"></param>
    /// <param name="pageSize"></param>
    /// <param name="defaultDbAlias"></param>
    /// <param name="cancellationToken"></param>
    /// <returns></returns>
    public Task<AppResponses<List<RaEmailOutbox>>> ObtenerOutboxPorEntidadAsync(string codigoProceso, string entidadNegocio, string idEntidadNegocio, int page, int pageSize, string defaultDbAlias, CancellationToken cancellationToken = default)
        => QueryListAsync<RaEmailOutbox>("ObtenerOutboxPorEntidad", "ra_email_outbox", defaultDbAlias, new Dictionary<string, object?> { ["codigo_proceso"] = codigoProceso, ["entidad_negocio"] = entidadNegocio, ["id_entidad_negocio"] = idEntidadNegocio, ["estado"] = 1 }, page, pageSize, cancellationToken, new[] { "created_at DESC" });
    /// <summary>
    /// Lista los correos que comparten un identificador de seguimiento, para revisar los mensajes relacionados con una misma operación.
    /// </summary>
    /// <Nombre> Melissa Urueta </nombre>
    /// <Fecha> 05/09/26 </fecha>
    /// <param name="correlationId"></param>
    /// <param name="page"></param>
    /// <param name="pageSize"></param>
    /// <param name="defaultDbAlias"></param>
    /// <param name="cancellationToken"></param>
    /// <returns></returns>
    public Task<AppResponses<List<RaEmailOutbox>>> ObtenerOutboxPorCorrelationIdAsync(string correlationId, int page, int pageSize, string defaultDbAlias, CancellationToken cancellationToken = default)
        => QueryListAsync<RaEmailOutbox>("ObtenerOutboxPorCorrelationId", "ra_email_outbox", defaultDbAlias, new Dictionary<string, object?> { ["correlation_id"] = correlationId, ["estado"] = 1 }, page, pageSize, cancellationToken, new[] { "created_at DESC" });
    /// <summary>
    /// Lista los correos asociados a una referencia del negocio, como respuesta-radicado-123.
    /// </summary>
    /// <Nombre> Melissa Urueta </nombre>
    /// <Fecha> 05/09/26 </fecha>
    /// <param name="referenciaFuncional"></param>
    /// <param name="page"></param>
    /// <param name="pageSize"></param>
    /// <param name="defaultDbAlias"></param>
    /// <param name="cancellationToken"></param>
    /// <returns></returns>
    public Task<AppResponses<List<RaEmailOutbox>>> ObtenerOutboxPorReferenciaFuncionalAsync(string referenciaFuncional, int page, int pageSize, string defaultDbAlias, CancellationToken cancellationToken = default)
        => QueryListAsync<RaEmailOutbox>("ObtenerOutboxPorReferenciaFuncional", "ra_email_outbox", defaultDbAlias, new Dictionary<string, object?> { ["referencia_funcional"] = referenciaFuncional, ["estado"] = 1 }, page, pageSize, cancellationToken, new[] { "created_at DESC" });
    /// <summary>
    /// Consulta el historial de estados de los correos de un radicado: por ejemplo, cuándo quedaron en cola o fueron enviados.
    /// </summary>
    /// <Nombre> Melissa Urueta </nombre>
    /// <Fecha> 05/09/26 </fecha>
    /// <param name="numeroRadicado"></param>
    /// <param name="page"></param>
    /// <param name="pageSize"></param>
    /// <param name="defaultDbAlias"></param>
    /// <param name="cancellationToken"></param>
    /// <returns></returns>
    public Task<AppResponses<List<RaEmailEstado>>> ObtenerEstadosPorRadicadoAsync(string numeroRadicado, int page, int pageSize, string defaultDbAlias, CancellationToken cancellationToken = default)
        => QueryListAsync<RaEmailEstado>("ObtenerEstadosPorRadicado", "ra_email_estado", defaultDbAlias, new Dictionary<string, object?> { ["numero_radicado"] = numeroRadicado, ["estado"] = 1 }, page, pageSize, cancellationToken, new[] { "created_at DESC" });
    /// <summary>
    /// Consulta el historial de estados de un correo específico mediante su messageId.
    /// </summary>
    /// <Nombre> Melissa Urueta </nombre>
    /// <Fecha> 05/09/26 </fecha>
    /// <param name="messageId"></param>
    /// <param name="defaultDbAlias"></param>
    /// <param name="cancellationToken"></param>
    /// <returns></returns>
    public Task<AppResponses<List<RaEmailEstado>>> ObtenerEstadosPorMessageIdAsync(string messageId, string defaultDbAlias, CancellationToken cancellationToken = default)
        => QueryListAsync<RaEmailEstado>("ObtenerEstadosPorMessageId", "ra_email_estado", defaultDbAlias, new Dictionary<string, object?> { ["message_id"] = messageId, ["estado"] = 1 }, 1, MaxPageSize, cancellationToken, new[] { "created_at DESC" });
    /// <summary>
    /// Consulta el historial de estados de los correos relacionados con un proceso y un registro del negocio.
    /// </summary>
    /// <param name="codigoProceso"></param>
    /// <param name="entidadNegocio"></param>
    /// <param name="idEntidadNegocio"></param>
    /// <param name="page"></param>
    /// <param name="pageSize"></param>
    /// <param name="defaultDbAlias"></param>
    /// <param name="cancellationToken"></param>
    /// <returns></returns>
    public Task<AppResponses<List<RaEmailEstado>>> ObtenerEstadosPorEntidadAsync(string codigoProceso, string entidadNegocio, string idEntidadNegocio, int page, int pageSize, string defaultDbAlias, CancellationToken cancellationToken = default)
        => QueryListAsync<RaEmailEstado>("ObtenerEstadosPorEntidad", "ra_email_estado", defaultDbAlias, new Dictionary<string, object?> { ["codigo_proceso"] = codigoProceso, ["entidad_negocio"] = entidadNegocio, ["id_entidad_negocio"] = idEntidadNegocio, ["estado"] = 1 }, page, pageSize, cancellationToken, new[] { "created_at DESC" });
    /// <summary>
    /// Busca las evidencias certificadas guardadas para los correos de un radicado.
    /// </summary>
    /// <param name="numeroRadicado"></param>
    /// <param name="page"></param>
    /// <param name="pageSize"></param>
    /// <param name="defaultDbAlias"></param>
    /// <param name="cancellationToken"></param>
    /// <returns></returns>
    public Task<AppResponses<List<RaEmailEvidenciaCertificada>>> ObtenerEvidenciasPorRadicadoAsync(string numeroRadicado, int page, int pageSize, string defaultDbAlias, CancellationToken cancellationToken = default)
        => QueryListAsync<RaEmailEvidenciaCertificada>("ObtenerEvidenciasPorRadicado", "ra_email_evidencia_certificada", defaultDbAlias, new Dictionary<string, object?> { ["numero_radicado"] = numeroRadicado, ["estado"] = 1 }, page, pageSize, cancellationToken, new[] { "created_at DESC" });
    /// <summary>
    /// Busca las evidencias certificadas guardadas para un correo específico.
    /// </summary>
    /// <param name="messageId"></param>
    /// <param name="defaultDbAlias"></param>
    /// <param name="cancellationToken"></param>
    /// <returns></returns>
    public Task<AppResponses<List<RaEmailEvidenciaCertificada>>> ObtenerEvidenciasPorMessageIdAsync(string messageId, string defaultDbAlias, CancellationToken cancellationToken = default)
        => QueryListAsync<RaEmailEvidenciaCertificada>("ObtenerEvidenciasPorMessageId", "ra_email_evidencia_certificada", defaultDbAlias, new Dictionary<string, object?> { ["message_id"] = messageId, ["estado"] = 1 }, 1, MaxPageSize, cancellationToken, new[] { "created_at DESC" });
    /// <summary>
    /// Lista los registros de fallos de envío asociados a un radicado, con los fallos más recientes primero. No filtra únicamente los pendientes.
    /// </summary>
    /// <param name="numeroRadicado"></param>
    /// <param name="page"></param>
    /// <param name="pageSize"></param>
    /// <param name="defaultDbAlias"></param>
    /// <param name="cancellationToken"></param>
    /// <returns></returns>
    public Task<AppResponses<List<RaEmailDlq>>> ObtenerDlqPorRadicadoAsync(string numeroRadicado, int page, int pageSize, string defaultDbAlias, CancellationToken cancellationToken = default)
        => QueryListAsync<RaEmailDlq>("ObtenerDlqPorRadicado", "ra_email_dlq", defaultDbAlias, new Dictionary<string, object?> { ["numero_radicado"] = numeroRadicado, ["estado"] = 1 }, page, pageSize, cancellationToken, new[] { "fallido_at DESC" });

    private async Task<AppResponses<T?>> QuerySingleAsync<T>(string method, string table, string defaultDbAlias, Dictionary<string, object?> filters, CancellationToken cancellationToken)
        where T : class
    {
        var validation = ValidateQuery(method, defaultDbAlias, filters, cancellationToken);
        if (validation is not null) return Failure<T?>(validation.Value.Code, validation.Value.Message);

        using var activity = StartActivity(method, table, defaultDbAlias, filters);
        var started = Stopwatch.GetTimestamp();

        try
        {
            var options = BuildQuery(table, defaultDbAlias, filters, 1, 1, null);
            var result = await _dapperCrudEngine.GetAllAsync<T>(options);
            var durationMs = Stopwatch.GetElapsedTime(started).TotalMilliseconds;
            var meta = BuildMeta(result, method, durationMs);

            if (!result.Success)
            {
                return EngineFailure<T?>(method, result.Message, meta, cause: result.Cause, engineCode: result.ErrorCode);
            }

            return Success(method, result.Data?.FirstOrDefault(), "Consulta ejecutada.", meta);
        }
        catch (Exception exception)
        {
            return ExceptionFailure<T?>(method, exception, started);
        }
    }

    private async Task<AppResponses<List<T>>> QueryListAsync<T>(string method, string table, string defaultDbAlias, Dictionary<string, object?> filters, int page, int pageSize, CancellationToken cancellationToken, IEnumerable<string>? orderBy)
        where T : class
    {
        var validation = ValidateQuery(method, defaultDbAlias, filters, cancellationToken);
        if (validation is not null) return Failure<List<T>>(validation.Value.Code, validation.Value.Message, new List<T>());

        validation = ValidatePage(page, pageSize);
        if (validation is not null) return Failure<List<T>>(validation.Value.Code, validation.Value.Message, new List<T>());

        using var activity = StartActivity(method, table, defaultDbAlias, filters);
        var started = Stopwatch.GetTimestamp();

        try
        {
            var options = BuildQuery(table, defaultDbAlias, filters, page, pageSize, orderBy);
            var result = await _dapperCrudEngine.GetAllAsync<T>(options);
            var durationMs = Stopwatch.GetElapsedTime(started).TotalMilliseconds;
            var meta = BuildMeta(result, method, durationMs);

            if (!result.Success)
            {
                return EngineFailure<List<T>>(method, result.Message, meta, new List<T>(), result.Cause, result.ErrorCode);
            }

            return Success(method, result.Data?.ToList() ?? new List<T>(), "Consulta ejecutada.", meta);
        }
        catch (Exception exception)
        {
            return ExceptionFailure<List<T>>(method, exception, started, new List<T>());
        }
    }

    private async Task<AppResponses<int>> InsertAsync<T>(string method, string table, string defaultDbAlias, T entity, Dictionary<string, object?> values, string keyName, CancellationToken cancellationToken)
        where T : class
    {
        var validation = ValidateEntity(method, defaultDbAlias, entity, values, cancellationToken);
        if (validation is not null) return Failure<int>(validation.Value.Code, validation.Value.Message, 0);

        using var activity = StartActivity(method, table, defaultDbAlias, values);
        var started = Stopwatch.GetTimestamp();

        try
        {
            var options = BuildWrite(table, defaultDbAlias, values, null);
            var result = await _dapperCrudEngine.InsertDynamicWithValidationAsync(options, GetCreatedBy(values), true, keyName);
            var durationMs = Stopwatch.GetElapsedTime(started).TotalMilliseconds;
            var meta = BuildMeta(result, method, durationMs);

            if (!result.Success && result.ErrorCode == 409 && table == "ra_email_idempotencia")
                return Failure<int>("EMAIL_IDEMPOTENCY_DUPLICATE",
                    "La clave de idempotencia ya fue registrada y no puede reutilizarse.", 0, meta);

            return result.Success
                ? Success(method, result.Data.FirstOrDefault(), "Registro creado.", meta)
                : EngineFailure<int>(method, result.Message, meta, 0, result.Cause, result.ErrorCode);
        }
        catch (Exception exception)
        {
            return ExceptionFailure(method, exception, started, 0);
        }
    }

    private async Task<AppResponses<bool>> UpdateAsync(string method, string table, string defaultDbAlias, Dictionary<string, object?> filters, Dictionary<string, object?> values, CancellationToken cancellationToken)
    {
        var validation = ValidateEntity(method, defaultDbAlias, values, values, cancellationToken);
        if (validation is not null) return Failure<bool>(validation.Value.Code, validation.Value.Message, false);

        validation = ValidateQuery(method, defaultDbAlias, filters, cancellationToken);
        if (validation is not null) return Failure<bool>(validation.Value.Code, validation.Value.Message, false);

        using var activity = StartActivity(method, table, defaultDbAlias, filters.Concat(values));
        var started = Stopwatch.GetTimestamp();

        try
        {
            var options = BuildWrite(table, defaultDbAlias, values, filters);
            var result = await _dapperCrudEngine.UpdateDynamicWithValidationAsync(options, GetCreatedBy(values));
            var durationMs = Stopwatch.GetElapsedTime(started).TotalMilliseconds;
            var meta = BuildMeta(result, method, durationMs);

            return result.Success
                ? Success(method, result.Data.FirstOrDefault(), "Registro actualizado.", meta)
                : EngineFailure<bool>(method, result.Message, meta, false, result.Cause, result.ErrorCode);
        }
        catch (Exception exception)
        {
            return ExceptionFailure(method, exception, started, false);
        }
    }

    private QueryOptions BuildQuery(string table, string defaultDbAlias, Dictionary<string, object?> filters, int page, int pageSize, IEnumerable<string>? orderBy)
    {
        var options = _dapperCrudEngine.CreateQuery();
        options.TableName = table;
        options.MapColumnAttributes = true;
        options.EnableAudit = false; // Email values/provider messages must not enter generic SQL audit logs.
        options.DefaultAlias = defaultDbAlias;
        options.Filters = SanitizeValues(filters).ToDictionary(pair => pair.Key, pair => pair.Value!);
        options.Limit = pageSize;
        options.Offset = (page - 1) * pageSize;
        options.OrderByFields = BuildOrderBy(orderBy);
        return options;
    }

    private QueryOptions BuildWrite(string table, string defaultDbAlias, Dictionary<string, object?> values, Dictionary<string, object?>? filters)
    {
        var options = _dapperCrudEngine.CreateQuery();
        options.TableName = table;
        options.DefaultAlias = defaultDbAlias;
        var sanitizedValues = SanitizeValues(values);
        options.CampoParameterRegla = sanitizedValues.Keys.Select(CreateCampoParameterRegla).ToList();
        options.ReglasValidacionCampo = sanitizedValues.ToDictionary(pair => pair.Key, pair => pair.Value!);
        options.UseValidateCampos = false;
        options.EnableAudit = false;

        if (filters is not null)
        {
            options.Filters = SanitizeValues(filters).ToDictionary(pair => pair.Key, pair => pair.Value!);
        }

        return options;
    }


    private static List<OrderByField> BuildOrderBy(IEnumerable<string>? orderBy)
    {
        if (orderBy is null) return new List<OrderByField>();

        return orderBy
            .Where(value => !string.IsNullOrWhiteSpace(value))
            .Select(value => value.Split(' ', StringSplitOptions.RemoveEmptyEntries))
            .Select(parts => new OrderByField
            {
                Column = parts[0],
                Direction = parts.Length > 1 ? parts[1] : "ASC"
            })
            .ToList();
    }

    private static CampoParameterRegla CreateCampoParameterRegla(string column)
        => new()
        {
            Nombre = column,
            CampoTipo = new CampoTipo { Tipo = "string" }
        };
    private static Dictionary<string, object?> SanitizeValues(Dictionary<string, object?> values)
        => values
            .Where(pair => pair.Value is not null)
            .Where(pair => pair.Value is not string text || !string.IsNullOrWhiteSpace(text))
            .ToDictionary(pair => pair.Key, pair => pair.Value);

    private static (string Code, string Message)? ValidateQuery(string method, string defaultDbAlias, Dictionary<string, object?> filters, CancellationToken cancellationToken)
    {
        if (cancellationToken.IsCancellationRequested) return ("EMAIL_REPOSITORY_CANCELLED", $"{method}: operacion cancelada.");
        if (string.IsNullOrWhiteSpace(defaultDbAlias)) return ("EMAIL_REPOSITORY_DB_ALIAS_REQUIRED", $"{method}: defaultDbAlias es obligatorio.");
        if (filters.Count == 0 || filters.All(pair => pair.Value is null || pair.Value is string text && string.IsNullOrWhiteSpace(text))) return ("EMAIL_REPOSITORY_FILTER_REQUIRED", $"{method}: debe informar al menos un filtro valido.");
        if (filters.Any(pair => pair.Key.StartsWith("id_", StringComparison.OrdinalIgnoreCase) && pair.Value is int value && value <= 0)) return ("EMAIL_REPOSITORY_ID_INVALID", $"{method}: identificador invalido.");
        return null;
    }

    private static (string Code, string Message)? ValidateEntity<T>(string method, string defaultDbAlias, T entity, Dictionary<string, object?> values, CancellationToken cancellationToken)
    {
        if (cancellationToken.IsCancellationRequested) return ("EMAIL_REPOSITORY_CANCELLED", $"{method}: operacion cancelada.");
        if (string.IsNullOrWhiteSpace(defaultDbAlias)) return ("EMAIL_REPOSITORY_DB_ALIAS_REQUIRED", $"{method}: defaultDbAlias es obligatorio.");
        if (entity is null) return ("EMAIL_REPOSITORY_ENTITY_REQUIRED", $"{method}: entidad requerida.");
        if (SanitizeValues(values).Count == 0) return ("EMAIL_REPOSITORY_VALUES_REQUIRED", $"{method}: no hay valores para persistir.");
        return null;
    }

    private static (string Code, string Message)? ValidateIdempotencyKey(string? key)
    {
        if (string.IsNullOrWhiteSpace(key))
            return ("EMAIL_IDEMPOTENCY_KEY_REQUIRED", "La clave de idempotencia es obligatoria.");
        if (key.Trim().Length > 180)
            return ("EMAIL_IDEMPOTENCY_KEY_TOO_LONG", "La clave de idempotencia no puede superar 180 caracteres.");
        return null;
    }
    private static (string Code, string Message)? ValidatePage(int page, int pageSize)
    {
        if (page <= 0) return ("EMAIL_REPOSITORY_PAGE_INVALID", "La pagina debe ser mayor a cero.");
        if (pageSize <= 0 || pageSize > MaxPageSize) return ("EMAIL_REPOSITORY_PAGE_SIZE_INVALID", $"El tamano de pagina debe estar entre 1 y {MaxPageSize}.");
        return null;
    }

    private Activity? StartActivity(string method, string table, string defaultDbAlias, IEnumerable<KeyValuePair<string, object?>> traceValues)
    {
        var activity = ActivitySource.StartActivity(method);
        activity?.SetTag("stage", "repository");
        activity?.SetTag("table", table);
        activity?.SetTag("defaultDbAlias", defaultDbAlias);

        foreach (var key in new[] { "message_id", "correlation_id", "codigo_proceso", "entidad_negocio", "id_entidad_negocio", "numero_radicado", "referencia_funcional" })
        {
            var value = traceValues.FirstOrDefault(pair => pair.Key == key).Value;
            if (value is not null) activity?.SetTag(key, value.ToString());
        }

        return activity;
    }

    private AppMeta BuildMeta<T>(QueryResult<T> result, string method, double durationMs)
        => new()
        {
            RequestId = Activity.Current?.TraceId.ToString() ?? Guid.NewGuid().ToString("N"),
            Status = result.Success ? "OK" : "ERROR",
            Total = result.TotalRecords ?? result.Data.Count(),
            Page = 1,
            PageSize = result.TotalRecords ?? result.Data.Count()
        };

    private static AppMeta BuildMeta(string method, double durationMs, string status)
        => new()
        {
            RequestId = Activity.Current?.TraceId.ToString() ?? Guid.NewGuid().ToString("N"),
            Status = status,
            Total = 0,
            Page = 1,
            PageSize = 0
        };

    private static AppResponses<T> Success<T>(string method, T data, string message, AppMeta? meta = null)
        => new()
        {
            success = true,
            message = message,
            data = data,
            meta = meta ?? BuildMeta(method, 0, "OK"),
            errors = Array.Empty<object>()
        };

    private static AppResponses<T> Failure<T>(string code, string message, T data = default!, AppMeta? meta = null, object[]? errors = null)
        => new()
        {
            success = false,
            message = message,
            data = data,
            meta = meta ?? BuildMeta(code, 0, "ERROR"),
            errors = errors ?? new object[]
            {
                new AppError
                {
                    Type = "Validation",
                    Code = code,
                    Message = message,
                    UserMessage = message
                }
            }
        };

    private AppResponses<T> EngineFailure<T>(string method, string message, AppMeta meta, T data = default!, Exception? cause = null, int? engineCode = null)
    {
        _logger.LogWarning("Email repository failure requestId={RequestId} stage=repository operation={Operation} errorCode={ErrorCode} metaStatus=ERROR", meta.RequestId, method, "EMAIL_REPOSITORY_ENGINE_FAILURE");
        return Failure("EMAIL_REPOSITORY_ENGINE_FAILURE", SanitizeMessage(message), data, meta,
            [new EmailRepositoryDiagnostic { Type = "Technical", Code = "EMAIL_REPOSITORY_ENGINE_FAILURE", Message = SanitizeMessage(message), UserMessage = "No fue posible completar la operacion de repositorio de correo.", Cause = cause, Operation = method, EngineCode = engineCode }]);
    }

    private AppResponses<T> ExceptionFailure<T>(string method, Exception exception, long started, T data = default!)
    {
        var durationMs = Stopwatch.GetElapsedTime(started).TotalMilliseconds;
        var meta = BuildMeta(method, durationMs, "ERROR");
        _logger.LogError("Email repository failure requestId={RequestId} stage=repository operation={Operation} errorCode={ErrorCode} metaStatus=ERROR durationMs={DurationMs}", meta.RequestId, method, "EMAIL_REPOSITORY_EXCEPTION", durationMs);
        return Failure("EMAIL_REPOSITORY_EXCEPTION", "No fue posible completar la operacion de repositorio de correo.", data, meta,
            [new EmailRepositoryDiagnostic { Type = "Technical", Code = "EMAIL_REPOSITORY_EXCEPTION", Message = "Repository operation failed.", UserMessage = "No fue posible completar la operacion de repositorio de correo.", Cause = exception, Operation = method }]);
    }

    private static string SanitizeMessage(string? message) => "Repository operation failed.";

    private static string GetCreatedBy(Dictionary<string, object?> values)
        => values.TryGetValue("created_by", out var createdBy) && createdBy is string text && !string.IsNullOrWhiteSpace(text)
            ? text
            : "system";

    private static Dictionary<string, object?> OutboxValues(RaEmailOutbox entity)
        => new()
        {
            ["id_email_proceso"] = entity.IdEmailProceso,
            ["codigo_proceso"] = entity.CodigoProceso,
            ["entidad_negocio"] = entity.EntidadNegocio,
            ["id_entidad_negocio"] = entity.IdEntidadNegocio,
            ["numero_radicado"] = entity.NumeroRadicado,
            ["referencia_funcional"] = entity.ReferenciaFuncional,
            ["message_id"] = entity.MessageId,
            ["correlation_id"] = entity.CorrelationId,
            ["idempotency_key"] = entity.IdempotencyKey,
            ["proveedor_envio"] = entity.ProveedorEnvio,
            ["tipo_envio"] = entity.TipoEnvio,
            ["requiere_certificado"] = entity.RequiereCertificado,
            ["from_email"] = entity.FromEmail,
            ["from_name"] = entity.FromName,
            ["to_emails"] = entity.ToEmails,
            ["cc_emails"] = entity.CcEmails,
            ["bcc_emails"] = entity.BccEmails,
            ["subject"] = entity.Subject,
            ["html_body"] = entity.HtmlBody,
            ["text_body"] = entity.TextBody,
            ["estado_envio"] = entity.EstadoEnvio,
            ["intento"] = entity.Intento,
            ["provider_message_id"] = entity.ProviderMessageId,
            ["queued_at"] = entity.QueuedAt,
            ["last_attempt_at"] = entity.LastAttemptAt,
            ["sent_at"] = entity.SentAt,
            ["delivered_at"] = entity.DeliveredAt,
            ["failed_at"] = entity.FailedAt,
            ["error_code"] = entity.ErrorCode,
            ["error_message"] = entity.ErrorMessage,
            ["id_email_outbox_origen"] = entity.IdEmailOutboxOrigen,
            ["message_id_origen"] = entity.MessageIdOrigen,
            ["tipo_operacion"] = entity.TipoOperacion,
            ["estado"] = entity.Estado == 0 ? 1 : entity.Estado,
            ["created_by"] = entity.CreatedBy
        };

    private static Dictionary<string, object?> OutboxStatusValues(RaEmailOutbox entity)
        => new()
        {
            ["estado_envio"] = entity.EstadoEnvio,
            ["intento"] = entity.Intento,
            ["provider_message_id"] = entity.ProviderMessageId,
            ["last_attempt_at"] = entity.LastAttemptAt,
            ["sent_at"] = entity.SentAt,
            ["delivered_at"] = entity.DeliveredAt,
            ["failed_at"] = entity.FailedAt,
            ["error_code"] = entity.ErrorCode,
            ["error_message"] = entity.ErrorMessage,
            ["updated_at"] = DateTime.UtcNow,
            ["created_by"] = entity.CreatedBy
        };

    private static Dictionary<string, object?> IdempotenciaValues(RaEmailIdempotencia entity)
        => new()
        {
            ["id_email_outbox"] = entity.IdEmailOutbox,
            ["idempotency_key"] = entity.IdempotencyKey,
            ["message_id"] = entity.MessageId,
            ["correlation_id"] = entity.CorrelationId,
            ["codigo_proceso"] = entity.CodigoProceso,
            ["entidad_negocio"] = entity.EntidadNegocio,
            ["id_entidad_negocio"] = entity.IdEntidadNegocio,
            ["numero_radicado"] = entity.NumeroRadicado,
            ["referencia_funcional"] = entity.ReferenciaFuncional,
            ["estado"] = entity.Estado == 0 ? 1 : entity.Estado,
            ["created_by"] = entity.CreatedBy
        };

    private static Dictionary<string, object?> EstadoValues(RaEmailEstado entity)
        => new()
        {
            ["id_email_outbox"] = entity.IdEmailOutbox,
            ["message_id"] = entity.MessageId,
            ["correlation_id"] = entity.CorrelationId,
            ["codigo_proceso"] = entity.CodigoProceso,
            ["entidad_negocio"] = entity.EntidadNegocio,
            ["id_entidad_negocio"] = entity.IdEntidadNegocio,
            ["numero_radicado"] = entity.NumeroRadicado,
            ["referencia_funcional"] = entity.ReferenciaFuncional,
            ["estado_envio"] = entity.EstadoEnvio,
            ["proveedor_envio"] = entity.ProveedorEnvio,
            ["tipo_envio"] = entity.TipoEnvio,
            ["provider_message_id"] = entity.ProviderMessageId,
            ["intento"] = entity.Intento,
            ["error_code"] = entity.ErrorCode,
            ["error_message"] = entity.ErrorMessage,
            ["observacion"] = entity.Observacion,
            ["estado"] = entity.Estado == 0 ? 1 : entity.Estado,
            ["created_by"] = entity.CreatedBy
        };

    private static Dictionary<string, object?> DlqValues(RaEmailDlq entity)
        => new()
        {
            ["id_email_outbox"] = entity.IdEmailOutbox,
            ["message_id"] = entity.MessageId,
            ["correlation_id"] = entity.CorrelationId,
            ["codigo_proceso"] = entity.CodigoProceso,
            ["entidad_negocio"] = entity.EntidadNegocio,
            ["id_entidad_negocio"] = entity.IdEntidadNegocio,
            ["numero_radicado"] = entity.NumeroRadicado,
            ["referencia_funcional"] = entity.ReferenciaFuncional,
            ["proveedor_envio"] = entity.ProveedorEnvio,
            ["tipo_envio"] = entity.TipoEnvio,
            ["payload"] = entity.Payload,
            ["intento"] = entity.Intento,
            ["error_code"] = entity.ErrorCode,
            ["error_message"] = entity.ErrorMessage,
            ["fallido_at"] = entity.FallidoAt == default ? DateTime.UtcNow : entity.FallidoAt,
            ["reprocesado"] = entity.Reprocesado,
            ["reprocesado_at"] = entity.ReprocesadoAt,
            ["reprocesado_by"] = entity.ReprocesadoBy,
            ["estado"] = entity.Estado == 0 ? 1 : entity.Estado,
            ["created_by"] = entity.CreatedBy
        };

    private static Dictionary<string, object?> DlqReprocesadoValues(RaEmailDlq entity)
        => new()
        {
            ["reprocesado"] = 1,
            ["reprocesado_at"] = entity.ReprocesadoAt ?? DateTime.UtcNow,
            ["reprocesado_by"] = entity.ReprocesadoBy,
            ["updated_at"] = DateTime.UtcNow,
            ["created_by"] = entity.CreatedBy ?? entity.ReprocesadoBy
        };

    private static Dictionary<string, object?> EvidenciaValues(RaEmailEvidenciaCertificada entity)
        => new()
        {
            ["id_email_outbox"] = entity.IdEmailOutbox,
            ["message_id"] = entity.MessageId,
            ["correlation_id"] = entity.CorrelationId,
            ["codigo_proceso"] = entity.CodigoProceso,
            ["entidad_negocio"] = entity.EntidadNegocio,
            ["id_entidad_negocio"] = entity.IdEntidadNegocio,
            ["numero_radicado"] = entity.NumeroRadicado,
            ["referencia_funcional"] = entity.ReferenciaFuncional,
            ["certimail_message_id"] = entity.CertimailMessageId,
            ["destinatario_original"] = entity.DestinatarioOriginal,
            ["destinatario_certificado"] = entity.DestinatarioCertificado,
            ["ruta_acuse_pdf"] = entity.RutaAcusePdf,
            ["ruta_cadena_custodia_xml"] = entity.RutaCadenaCustodiaXml,
            ["hash_acuse_pdf"] = entity.HashAcusePdf,
            ["hash_cadena_custodia_xml"] = entity.HashCadenaCustodiaXml,
            ["fecha_envio"] = entity.FechaEnvio,
            ["fecha_entrega"] = entity.FechaEntrega,
            ["fecha_apertura"] = entity.FechaApertura,
            ["fecha_estampado_legal"] = entity.FechaEstampadoLegal,
            ["estado_traza_smtp"] = entity.EstadoTrazaSmtp,
            ["estado_evidencia"] = entity.EstadoEvidencia,
            ["observacion"] = entity.Observacion,
            ["estado"] = entity.Estado == 0 ? 1 : entity.Estado,
            ["created_by"] = entity.CreatedBy
        };

    private static Dictionary<string, object?> EvidenciaUpdateValues(RaEmailEvidenciaCertificada entity)
        => new()
        {
            ["certimail_message_id"] = entity.CertimailMessageId,
            ["ruta_acuse_pdf"] = entity.RutaAcusePdf,
            ["ruta_cadena_custodia_xml"] = entity.RutaCadenaCustodiaXml,
            ["hash_acuse_pdf"] = entity.HashAcusePdf,
            ["hash_cadena_custodia_xml"] = entity.HashCadenaCustodiaXml,
            ["fecha_envio"] = entity.FechaEnvio,
            ["fecha_entrega"] = entity.FechaEntrega,
            ["fecha_apertura"] = entity.FechaApertura,
            ["fecha_estampado_legal"] = entity.FechaEstampadoLegal,
            ["estado_traza_smtp"] = entity.EstadoTrazaSmtp,
            ["estado_evidencia"] = entity.EstadoEvidencia,
            ["observacion"] = entity.Observacion,
            ["updated_at"] = DateTime.UtcNow,
            ["created_by"] = entity.CreatedBy
        };
}

