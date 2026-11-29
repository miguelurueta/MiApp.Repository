using System.Text.RegularExpressions;
using MiApp.Models.Models.DocumentProcessing.Core;
using MiApp.Models.Models.DocumentProcessing.Ocr;
using MiApp.Models.Models.DocumentProcessing.Office;
using MiApp.Models.Models.DocumentProcessing.IntegracionAlmacenamientoContextoSolicitud;

namespace MiApp.Repository.Repositorio.DocumentProcessing.IntegracionAlmacenamientoContextoSolicitud;

/// <summary>Persiste identidad e idempotencia de comandos administrativos; no ejecuta procesamiento ni concede permisos.</summary>
public interface IStorageProcessingAdministrativeOperationRepository
{
    /// <summary>Consulta una operación opaca dentro del ámbito resuelto por el servidor.</summary>
    /// <param name="scope">Alias y ámbito acreditados por la aplicación.</param>
    /// <param name="operationId">Identificador público hexadecimal de 32 caracteres.</param>
    /// <param name="cancellationToken">Cancelación de la lectura.</param>
    /// <returns>Comando persistido o null cuando no es visible en el ámbito.</returns>
    Task<StorageProcessingAdministrativeOperation?> ConsultarComandoAsync(StorageProcessingScope scope, string operationId, CancellationToken cancellationToken = default);

    /// <summary>Registra un comando o recupera su replay equivalente sin modificar actor, revisión ni correlación originales.</summary>
    /// <param name="scope">Base y ámbito acreditados.</param>
    /// <param name="cabinet">Gabinete canónico previamente autorizado.</param>
    /// <param name="kind">retry, backfill o resume.</param>
    /// <param name="targetId">Objetivo positivo para retry/resume; null para alta de backfill.</param>
    /// <param name="expectedRevision">Revisión del objetivo; cero para alta de backfill.</param>
    /// <param name="idempotencyKey">Clave del cliente acotada al ámbito, gabinete, tipo y objetivo.</param>
    /// <param name="canonicalPayload">Representación canónica de los campos funcionales validados por el servicio.</param>
    /// <param name="actorId">Actor administrativo resuelto en servidor.</param>
    /// <param name="requestId">Correlación del comando original.</param>
    /// <param name="cancellationToken">Cancelación de la transacción.</param>
    /// <returns>Comando nuevo o el original si el payload coincide; conflicto controlado si la clave cambia de significado.</returns>
    Task<StorageProcessingAdministrativeOperation> RegistrarComandoAsync(StorageProcessingScope scope, string cabinet, string kind, long? targetId,
        long expectedRevision, string idempotencyKey, string canonicalPayload, int actorId, string requestId, CancellationToken cancellationToken = default);

    /// <summary>Confirma comando y transición de reintento en una transacción, sin encolar ni ejecutar OCR dentro de HTTP.</summary>
    /// <param name="identity">Identidad de documento autorizada y resuelta en servidor.</param>
    /// <param name="intentId">Intención fallida que se solicita recuperar.</param>
    /// <param name="expectedRevision">Revisión observada por el administrador.</param>
    /// <param name="idempotencyKey">Clave del comando que se conserva en replay.</param>
    /// <param name="verifiedContentVersion">Versión del conjunto que el servicio acaba de verificar sin escrituras.</param>
    /// <param name="dispatchEnabled">Gate de despacho del servidor; no proviene del cliente.</param>
    /// <param name="actorId">Actor administrativo acreditado.</param>
    /// <param name="requestId">Correlación de aceptación.</param>
    /// <param name="cancellationToken">Cancelación de la transacción.</param>
    /// <returns>Operación original en replay o nueva aceptación atómica; conflicto ante estado, versión, revisión o lease incompatible.</returns>
    Task<StorageProcessingAdministrativeOperation> RegistrarReintentoAsync(StorageProcessingIdentity identity, long intentId, long expectedRevision,
        string idempotencyKey, string verifiedContentVersion, bool dispatchEnabled, int actorId, string requestId, CancellationToken cancellationToken = default);
    /// <summary>Confirma el registro administrativo y el backfill existente en un único commit/rollback sin ejecutar trabajo.</summary>
    /// <param name="identity">Identidad acreditada del gabinete, sin significado de permiso de lectura.</param>
    /// <param name="idempotencyKey">Clave administrativa del cliente.</param>
    /// <param name="batchSize">Tamaño de lote del backfill.</param>
    /// <param name="dispatchEnabled">Gate de despacho del servidor.</param>
    /// <param name="actorId">Actor administrativo acreditado.</param>
    /// <param name="requestId">Correlación original.</param>
    /// <param name="cancellationToken">Cancelación de la transacción.</param>
    /// <returns>Comando vinculado al checkpoint durable existente o replay equivalente.</returns>
    Task<StorageProcessingAdministrativeOperation> RegistrarBackfillAsync(StorageProcessingIdentity identity, string idempotencyKey, int batchSize, bool dispatchEnabled, int actorId, string requestId, CancellationToken cancellationToken = default);

    /// <summary>Registra reanudación idempotente y cambia el recurso original en la misma transacción, conservando su identidad pública.</summary>
    /// <param name="scope">Base y ámbito del servidor.</param>
    /// <param name="original">Operación original previamente acreditada.</param>
    /// <param name="expectedRevision">Revisión del backfill o intención subyacente.</param>
    /// <param name="idempotencyKey">Clave de reanudación acotada a la operación original.</param>
    /// <param name="verifiedContentVersion">Versión física comprobada para reanudación de retry; null en backfill.</param>
    /// <param name="dispatchEnabled">Gate de despacho del servidor.</param>
    /// <param name="actorId">Actor administrativo acreditado.</param>
    /// <param name="requestId">Correlación de la reanudación.</param>
    /// <param name="cancellationToken">Cancelación de la transacción.</param>
    /// <returns>Comando de reanudación privado; la frontera devuelve la identidad pública de la operación original.</returns>
    Task<StorageProcessingAdministrativeOperation> RegistrarReanudacionAsync(StorageProcessingScope scope, StorageProcessingAdministrativeOperation original, long expectedRevision, string idempotencyKey, string? verifiedContentVersion, bool dispatchEnabled, int actorId, string requestId, CancellationToken cancellationToken = default);

    /// <summary>Consulta un replay equivalente antes de verificar una versión física que pudo cambiar después de la aceptación original.</summary>
    /// <param name="scope">Ámbito acreditado del servidor.</param>
    /// <param name="cabinet">Gabinete canónico autorizado.</param>
    /// <param name="kind">Tipo de comando retry, backfill o resume.</param>
    /// <param name="targetId">Objetivo original del comando, null solo en backfill.</param>
    /// <param name="expectedRevision">Revisión incluida en el payload original.</param>
    /// <param name="idempotencyKey">Clave de repetición del cliente.</param>
    /// <param name="canonicalPayload">Payload funcional canónico a comparar.</param>
    /// <param name="cancellationToken">Cancelación de la consulta.</param>
    /// <returns>Comando equivalente o null; payload distinto produce conflicto sin mutación.</returns>
    Task<StorageProcessingAdministrativeOperation?> ConsultarComandoEquivalenteAsync(StorageProcessingScope scope, string cabinet, string kind, long? targetId, long expectedRevision, string idempotencyKey, string canonicalPayload, CancellationToken cancellationToken = default);
}

/// <summary>Usa el store transaccional existente y una clave única durable; no es un worker ni una cola paralela.</summary>
/// <param name="store">Persistencia Dapper del módulo, responsable de commit, rollback y causas diagnósticas.</param>
/// <param name="backfillRepository">Repositorio existente para compartir el alta y checkpoint; opcional para consumidores internos anteriores.</param>
public sealed class StorageProcessingAdministrativeOperationRepository(StorageProcessingStore store, IStorageProcessingBackfillRepository? backfillRepository = null) : IStorageProcessingAdministrativeOperationRepository
{
    private IStorageProcessingBackfillRepository Backfills => backfillRepository ?? new StorageProcessingBackfillRepository(store, new StorageProcessingIntentRepository(store));
    /// <summary>Consulta un identificador público sin permitir lectura de otro ámbito.</summary>
    /// <param name="scope">Ámbito autenticado.</param>
    /// <param name="operationId">Identificador hexadecimal opaco.</param>
    /// <param name="cancellationToken">Cancelación de la lectura.</param>
    /// <returns>Registro visible o null; los fallos de datos conservan el diagnóstico del store.</returns>
    public Task<StorageProcessingAdministrativeOperation?> ConsultarComandoAsync(StorageProcessingScope scope, string operationId, CancellationToken cancellationToken = default)
    {
        if (!Regex.IsMatch(operationId ?? "", @"\A[a-f0-9]{32}\z"))
            throw new StorageProcessingException("STORAGE_PROCESSING_OPERATION_INVALID");
        return store.Transaction(scope, async session =>
            (await session.Rows<StorageProcessingAdministrativeOperation>("admin_operation", new() { ["operation_id"] = operationId! }, limit: 1)).SingleOrDefault(), cancellationToken);
    }

    /// <summary>Aplica idempotencia por identidad completa y compara el payload antes de devolver un replay.</summary>
    /// <param name="scope">Base y ámbito resueltos por el servidor.</param>
    /// <param name="cabinet">Gabinete canónico acreditado.</param>
    /// <param name="kind">Tipo permitido de comando administrativo.</param>
    /// <param name="targetId">Objetivo del comando; null solo para nuevo backfill.</param>
    /// <param name="expectedRevision">Revisión esperada incluida en la comparación del payload.</param>
    /// <param name="idempotencyKey">Clave de repetición, sin significado de autorización.</param>
    /// <param name="canonicalPayload">Payload funcional canónico sin secretos ni ubicación física.</param>
    /// <param name="actorId">Actor administrativo acreditado.</param>
    /// <param name="requestId">Correlación que se conserva en el comando nuevo.</param>
    /// <param name="cancellationToken">Cancelación del registro.</param>
    /// <returns>Registro único o replay equivalente; payload distinto produce conflicto conservando la causa.</returns>
    public Task<StorageProcessingAdministrativeOperation> RegistrarComandoAsync(StorageProcessingScope scope, string cabinet, string kind, long? targetId,
        long expectedRevision, string idempotencyKey, string canonicalPayload, int actorId, string requestId, CancellationToken cancellationToken = default) =>
        RegistrarConTransicionAsync(scope, cabinet, kind, targetId, expectedRevision, idempotencyKey, canonicalPayload, actorId, requestId, null, cancellationToken);

    /// <summary>Confirma comando y transición de reintento en una transacción, sin encolar ni ejecutar OCR dentro de HTTP.</summary>
    /// <param name="identity">Identidad de documento autorizada y resuelta en servidor.</param>
    /// <param name="intentId">Intención fallida que se solicita recuperar.</param>
    /// <param name="expectedRevision">Revisión observada por el administrador.</param>
    /// <param name="idempotencyKey">Clave del comando que se conserva en replay.</param>
    /// <param name="verifiedContentVersion">Versión del conjunto que el servicio acaba de verificar sin escrituras.</param>
    /// <param name="dispatchEnabled">Gate de despacho del servidor; no proviene del cliente.</param>
    /// <param name="actorId">Actor administrativo acreditado.</param>
    /// <param name="requestId">Correlación de aceptación.</param>
    /// <param name="cancellationToken">Cancelación de la transacción.</param>
    /// <returns>Operación original en replay o nueva aceptación atómica; conflicto ante estado, versión, revisión o lease incompatible.</returns>
    public Task<StorageProcessingAdministrativeOperation> RegistrarReintentoAsync(StorageProcessingIdentity identity, long intentId, long expectedRevision,
        string idempotencyKey, string verifiedContentVersion, bool dispatchEnabled, int actorId, string requestId, CancellationToken cancellationToken = default)
    {
        if (identity.DocumentId <= 0 || intentId <= 0 || !Regex.IsMatch(verifiedContentVersion ?? "", @"\A[a-f0-9]{64}\z"))
            throw new StorageProcessingException("STORAGE_PROCESSING_OPERATION_INVALID");
        return RegistrarConTransicionAsync(identity.Scope, identity.Cabinet, "retry", intentId, expectedRevision, idempotencyKey,
            "retry", actorId, requestId,
            (session, command) => PrepararReintentoAsync(session, command, identity, intentId, expectedRevision, verifiedContentVersion!, dispatchEnabled), cancellationToken);
    }

    /// <summary>Comparte registro idempotente y mutación interna; el replay se resuelve antes de volver a ejecutar la transición.</summary>
    /// <param name="scope">Ámbito del servidor.</param>
    /// <param name="cabinet">Gabinete canónico acreditado.</param>
    /// <param name="kind">Tipo de comando.</param>
    /// <param name="targetId">Objetivo según tipo.</param>
    /// <param name="expectedRevision">Revisión esperada del objetivo.</param>
    /// <param name="idempotencyKey">Clave de replay.</param>
    /// <param name="canonicalPayload">Payload canónico funcional.</param>
    /// <param name="actorId">Actor administrativo.</param>
    /// <param name="requestId">Correlación original.</param>
    /// <param name="transition">Mutación interna opcional que comparte commit y rollback con el comando.</param>
    /// <param name="cancellationToken">Cancelación de la transacción.</param>
    /// <returns>Registro nuevo confirmado junto a la mutación o replay original sin mutación.</returns>
    private async Task<StorageProcessingAdministrativeOperation> RegistrarConTransicionAsync(StorageProcessingScope scope, string cabinet, string kind, long? targetId,
        long expectedRevision, string idempotencyKey, string canonicalPayload, int actorId, string requestId,
        Func<StorageProcessingStore.Session, StorageProcessingAdministrativeOperation, Task>? transition, CancellationToken cancellationToken)
    {
        if (!Regex.IsMatch(cabinet ?? "", @"\A[A-Za-z0-9_]{1,80}\z") || actorId <= 0
            || kind is not ("retry" or "backfill" or "resume")
            || kind == "backfill" && (targetId.HasValue || expectedRevision != 0)
            || kind != "backfill" && (targetId is null or <= 0 || expectedRevision <= 0))
            throw new StorageProcessingException("STORAGE_PROCESSING_OPERATION_INVALID");
        StorageProcessingCanonicalIdentity.Required(requestId, 120);
        StorageProcessingCanonicalIdentity.Required(canonicalPayload, 16384);
        var target = targetId.HasValue ? StorageProcessingCanonicalIdentity.Number(targetId.Value) : "";
        var key = StorageProcessingCanonicalIdentity.Encode("storage-admin-command-key-v1", scope.ScopeKey, cabinet!, kind, target,
            StorageProcessingCanonicalIdentity.Required(idempotencyKey, 120));
        var payload = StorageProcessingCanonicalIdentity.Encode("storage-admin-command-payload-v1", scope.ScopeKey, cabinet!, kind, target,
            StorageProcessingCanonicalIdentity.Number(expectedRevision), canonicalPayload).CanonicalBase64;
        try
        {
            return await store.Transaction(scope, async session =>
            {
                var previous = await ConsultarReplayAsync(session, key.Digest, cabinet!, payload);
                if (previous is not null) return previous;
                var result = new StorageProcessingAdministrativeOperation
                {
                    OperationId = Guid.NewGuid().ToString("N"), OperationKey = key.Digest, CanonicalRequest = payload,
                    ScopeKey = scope.ScopeKey, Cabinet = cabinet!, Kind = kind, TargetId = targetId,
                    ExpectedRevision = expectedRevision, Status = "accepted", ActorId = actorId,
                    RequestId = requestId, CreatedAt = await session.UtcNowAsync()
                };
                if (transition is not null) await transition(session, result);
                result.Id = await session.Insert("admin_operation", result);
                return result;
            }, cancellationToken);
        }
        catch (Exception error) when (StorageProcessingStore.IsDuplicate(error))
        {
            return await store.Transaction(scope, async session =>
                await ConsultarReplayAsync(session, key.Digest, cabinet!, payload)
                ?? throw new StorageProcessingException("STORAGE_PROCESSING_OPERATION_CONFLICT"), cancellationToken);
        }
    }

    /// <summary>Compara representación completa y gabinete para no confundir una colisión o un payload diferente con replay.</summary>
    /// <param name="session">Transacción del ámbito actual.</param>
    /// <param name="key">Digest de identidad administrativa.</param>
    /// <param name="cabinet">Gabinete canónico esperado.</param>
    /// <param name="payload">Representación canónica funcional esperada.</param>
    /// <returns>Registro equivalente o null si no existe; diferencia genera conflicto.</returns>
    private static async Task<StorageProcessingAdministrativeOperation?> ConsultarReplayAsync(StorageProcessingStore.Session session, string key, string cabinet, string payload)
    {
        var previous = (await session.Rows<StorageProcessingAdministrativeOperation>("admin_operation", new() { ["operation_key"] = key }, true, 1)).SingleOrDefault();
        if (previous is not null && (previous.Cabinet != cabinet || previous.CanonicalRequest != payload))
            throw new StorageProcessingException("STORAGE_PROCESSING_OPERATION_CONFLICT");
        return previous;
    }

    /// <summary>Revalida y marca recuperación manual para el dispatcher existente sin modificar ni crear jobs en HTTP.</summary>
    /// <param name="session">Transacción compartida con el registro del comando.</param>
    /// <param name="command">Comando nuevo cuyo estado de aceptación refleja la pausa efectiva.</param>
    /// <param name="identity">Identidad documental acreditada.</param>
    /// <param name="intentId">Intención fallida objetivo.</param>
    /// <param name="expectedRevision">Revisión esperada por el administrador.</param>
    /// <param name="verifiedContentVersion">Versión física comprobada por el servicio antes de la transacción.</param>
    /// <param name="dispatchEnabled">Gate de despacho del servidor.</param>
    /// <returns>Tarea que confirma la preparación o lanza un conflicto que revierte también el comando.</returns>
    private static async Task PrepararReintentoAsync(StorageProcessingStore.Session session, StorageProcessingAdministrativeOperation command,
        StorageProcessingIdentity identity, long intentId, long expectedRevision, string verifiedContentVersion, bool dispatchEnabled)
    {
        var basis = (await session.Rows<StorageProcessingPolicy>("policy", new() { ["cabinet"] = "" }, true, 1)).SingleOrDefault();
        var cabinet = (await session.Rows<StorageProcessingPolicy>("policy", new() { ["cabinet"] = identity.Cabinet }, true, 1)).SingleOrDefault();
        var enabled = cabinet?.Mode == "enabled" || (cabinet?.Mode ?? "inherit") == "inherit" && basis?.Mode == "enabled";
        var canDispatch = dispatchEnabled && enabled && basis?.Paused != true && cabinet?.Paused != true;
        var row = (await session.Rows<StorageProcessingIntent>("intent", new() { ["id"] = intentId, ["cabinet"] = identity.Cabinet, ["document_id"] = identity.DocumentId }, true, 1)).SingleOrDefault()
            ?? throw new StorageProcessingException("STORAGE_PROCESSING_INTENT_NOT_FOUND");
        var now = await session.UtcNowAsync();
        if (row.Revision != expectedRevision || row.LeaseUntil > now)
            throw new StorageProcessingException("STORAGE_PROCESSING_REVISION_CONFLICT");
        if (row.Status != "failed") throw new StorageProcessingException("STORAGE_PROCESSING_RETRY_NOT_RECOVERABLE");
        var latest = (await session.Rows<StorageProcessingIntent>("intent", new() { ["cabinet"] = identity.Cabinet, ["document_id"] = identity.DocumentId }, true, 1, descending: true)).Single();
        if (latest.Id != intentId || row.ManifestId is null || row.DedupeKey is null || row.ContentVersion != verifiedContentVersion
            || !await session.DocumentExists(identity))
            throw new StorageProcessingException("STORAGE_PROCESSING_RETRY_NOT_RECOVERABLE");
        var retryable = 0; var dispatchCount = 0; long after = 0;
        while (true)
        {
            var page = await session.Rows<StorageProcessingDispatch>("dispatch", new() { ["intent_id"] = intentId }, true, 100, afterId: after);
            if (page.Length == 0) break;
            foreach (var dispatch in page)
            {
                dispatchCount++;
                if (dispatch.DocprocJobId is null) continue;
                var parent = (await session.Rows<DocumentProcessingJob>("ra_docproc_job", new() { ["id"] = dispatch.DocprocJobId.Value }, true, 1)).SingleOrDefault();
                if (parent is null || parent.StoredGabinete != identity.Cabinet || parent.StoredIdDocumento != identity.DocumentId)
                    throw new StorageProcessingException("STORAGE_PROCESSING_JOB_IDENTITY_MISMATCH");
                string? status = null; string? code = null;
                if (dispatch.OcrJobId.HasValue)
                {
                    var child = (await session.Rows<OcrJob>("ra_ocr_job", new() { ["id"] = dispatch.OcrJobId.Value }, true, 1)).SingleOrDefault()
                        ?? throw new StorageProcessingException("STORAGE_PROCESSING_PROCESSOR_JOB_MISSING");
                    status = child.Status; code = child.ErrorCode;
                }
                else if (dispatch.OfficeJobId.HasValue)
                {
                    var child = (await session.Rows<OfficeJob>("ra_office_job", new() { ["id"] = dispatch.OfficeJobId.Value }, true, 1)).SingleOrDefault()
                        ?? throw new StorageProcessingException("STORAGE_PROCESSING_PROCESSOR_JOB_MISSING");
                    status = child.Status; code = child.ErrorCode;
                }
                if (status is "queued" or "processing" or "retry_pending")
                    throw new StorageProcessingException("STORAGE_PROCESSING_RETRY_NOT_RECOVERABLE");
                if (status != "failed") continue;
                if (code is not ("CTX_HIST_OCR_TIMEOUT" or "OCR_TIMEOUT" or "OCR_JOB_TIMEOUT" or "OFFICE_CONVERSION_TIMEOUT" or "OFFICE_PROVIDER_TIMEOUT" or "OFFICE_WORKER_TIMEOUT"))
                    throw new StorageProcessingException("STORAGE_PROCESSING_RETRY_NOT_RECOVERABLE");
                if (!await session.Update("dispatch", new() { ["id"] = dispatch.Id, ["revision"] = dispatch.Revision },
                    new() { ["status"] = "retry_requested", ["revision"] = checked(dispatch.Revision + 1) }, scoped: false))
                    throw new StorageProcessingException("STORAGE_PROCESSING_REVISION_CONFLICT");
                retryable++;
            }
            after = page[^1].Id;
        }
        if (retryable == 0 && !(dispatchCount == 0 && row.LastErrorCode == "STORAGE_PROCESSING_DISPATCH_FAILED"))
            throw new StorageProcessingException("STORAGE_PROCESSING_RETRY_NOT_RECOVERABLE");
        var target = canDispatch ? "ready" : "paused";
        StorageProcessingIntentStateMachine.Validate("failed", target,
            new(PhysicalConfirmed: true, ManifestStable: true, PolicyAllowsDispatch: canDispatch, RetryableFailure: true));
        if (!await session.Update("intent", new() { ["id"] = intentId, ["revision"] = expectedRevision, ["status"] = "failed" },
            new() { ["status"] = target, ["revision"] = checked(expectedRevision + 1), ["lease_owner"] = null,
                ["lease_until"] = null, ["next_attempt_at"] = null, ["last_error_code"] = null, ["updated_at"] = now }))
            throw new StorageProcessingException("STORAGE_PROCESSING_REVISION_CONFLICT");
        command.Status = canDispatch ? "accepted" : "paused";
    }

    /// <summary>Confirma el registro administrativo y el backfill existente en un único commit/rollback sin ejecutar trabajo.</summary>
    /// <param name="identity">Identidad acreditada del gabinete, sin significado de permiso de lectura.</param>
    /// <param name="idempotencyKey">Clave administrativa del cliente.</param>
    /// <param name="batchSize">Tamaño de lote del backfill.</param>
    /// <param name="dispatchEnabled">Gate de despacho del servidor.</param>
    /// <param name="actorId">Actor administrativo acreditado.</param>
    /// <param name="requestId">Correlación original.</param>
    /// <param name="cancellationToken">Cancelación de la transacción.</param>
    /// <returns>Comando vinculado al checkpoint durable existente o replay equivalente.</returns>
    public Task<StorageProcessingAdministrativeOperation> RegistrarBackfillAsync(StorageProcessingIdentity identity, string idempotencyKey, int batchSize, bool dispatchEnabled, int actorId, string requestId, CancellationToken cancellationToken = default)
    {
        if (batchSize is < 1 or > 100) throw new StorageProcessingException("STORAGE_PROCESSING_BACKFILL_INVALID");
        return RegistrarConTransicionAsync(identity.Scope, identity.Cabinet, "backfill", null, 0, idempotencyKey,
            "batch=" + StorageProcessingCanonicalIdentity.Number(batchSize), actorId, requestId, async (session, command) =>
            {
                var allowed = await ConsultarDespachoPermitidoAsync(session, identity.Cabinet, dispatchEnabled);
                var backfill = await Backfills.RegistrarBackfillEnTransaccionAsync(session, identity, idempotencyKey, batchSize, actorId, requestId, cancellationToken, !allowed);
                command.BackfillId = backfill.Id;
                command.Status = backfill.Status;
            }, cancellationToken);
    }

    /// <summary>Registra reanudación idempotente y cambia el recurso original en la misma transacción, conservando su identidad pública.</summary>
    /// <param name="scope">Base y ámbito del servidor.</param>
    /// <param name="original">Operación original previamente acreditada.</param>
    /// <param name="expectedRevision">Revisión del backfill o intención subyacente.</param>
    /// <param name="idempotencyKey">Clave de reanudación acotada a la operación original.</param>
    /// <param name="verifiedContentVersion">Versión física comprobada para reanudación de retry; null en backfill.</param>
    /// <param name="dispatchEnabled">Gate de despacho del servidor.</param>
    /// <param name="actorId">Actor administrativo acreditado.</param>
    /// <param name="requestId">Correlación de la reanudación.</param>
    /// <param name="cancellationToken">Cancelación de la transacción.</param>
    /// <returns>Comando de reanudación privado; la frontera devuelve la identidad pública de la operación original.</returns>
    public Task<StorageProcessingAdministrativeOperation> RegistrarReanudacionAsync(StorageProcessingScope scope, StorageProcessingAdministrativeOperation original, long expectedRevision, string idempotencyKey, string? verifiedContentVersion, bool dispatchEnabled, int actorId, string requestId, CancellationToken cancellationToken = default)
    {
        if (original is null || original.Id <= 0 || original.ScopeKey != scope.ScopeKey || original.Kind is not ("backfill" or "retry"))
            throw new StorageProcessingException("STORAGE_PROCESSING_OPERATION_NOT_FOUND");
        return RegistrarConTransicionAsync(scope, original.Cabinet, "resume", original.Id, expectedRevision, idempotencyKey,
            "resume", actorId, requestId, async (session, command) =>
            {
                var stored = (await session.Rows<StorageProcessingAdministrativeOperation>("admin_operation", new() { ["id"] = original.Id, ["operation_id"] = original.OperationId }, true, 1)).SingleOrDefault()
                    ?? throw new StorageProcessingException("STORAGE_PROCESSING_OPERATION_NOT_FOUND");
                if (stored.Cabinet != original.Cabinet || stored.Kind != original.Kind)
                    throw new StorageProcessingException("STORAGE_PROCESSING_IDENTITY_CONFLICT");
                var allowed = await ConsultarDespachoPermitidoAsync(session, original.Cabinet, dispatchEnabled);
                var now = await session.UtcNowAsync();
                if (stored.Kind == "backfill")
                {
                    var row = (await session.Rows<StorageProcessingBackfill>("backfill", new() { ["id"] = stored.BackfillId ?? 0, ["cabinet"] = stored.Cabinet }, true, 1)).SingleOrDefault()
                        ?? throw new StorageProcessingException("STORAGE_PROCESSING_BACKFILL_NOT_FOUND");
                    if (row.Revision != expectedRevision || row.Status is not ("paused" or "failed") || row.LeaseUntil > now)
                        throw new StorageProcessingException("STORAGE_PROCESSING_REVISION_CONFLICT");
                    if (allowed)
                        row = await Backfills.ReanudarBackfillEnTransaccionAsync(session, stored.Cabinet, row.Id, expectedRevision, actorId, requestId, cancellationToken);
                    else
                    {
                        if (!await session.Update("backfill", new() { ["id"] = row.Id, ["revision"] = row.Revision },
                            new() { ["status"] = "paused", ["revision"] = checked(row.Revision + 1), ["actor_id"] = actorId,
                                ["request_id"] = requestId, ["updated_at"] = now, ["lease_owner"] = null, ["lease_until"] = null, ["next_attempt_at"] = null }))
                            throw new StorageProcessingException("STORAGE_PROCESSING_REVISION_CONFLICT");
                        row.Status = "paused";
                    }
                    command.BackfillId = row.Id;
                    command.Status = row.Status;
                }
                else
                {
                    var intent = (await session.Rows<StorageProcessingIntent>("intent", new() { ["id"] = stored.TargetId ?? 0, ["cabinet"] = stored.Cabinet }, true, 1)).SingleOrDefault()
                        ?? throw new StorageProcessingException("STORAGE_PROCESSING_INTENT_NOT_FOUND");
                    var identity = new StorageProcessingIdentity(scope, stored.Cabinet, intent.DocumentId);
                    if (intent.Status == "failed")
                        await PrepararReintentoAsync(session, command, identity, intent.Id, expectedRevision, verifiedContentVersion ?? "", dispatchEnabled);
                    else
                    {
                        if (intent.Status != "paused" || intent.Revision != expectedRevision || intent.LeaseUntil > now)
                            throw new StorageProcessingException("STORAGE_PROCESSING_REVISION_CONFLICT");
                        var latest = (await session.Rows<StorageProcessingIntent>("intent", new() { ["cabinet"] = stored.Cabinet, ["document_id"] = intent.DocumentId }, true, 1, descending: true)).Single();
                        if (intent.ManifestId is null || latest.Id != intent.Id || string.IsNullOrWhiteSpace(verifiedContentVersion)
                            || intent.ContentVersion != verifiedContentVersion || !await session.DocumentExists(identity))
                            throw new StorageProcessingException("STORAGE_PROCESSING_RETRY_NOT_RECOVERABLE");
                        var target = allowed ? "ready" : "paused";
                        if (allowed)
                            StorageProcessingIntentStateMachine.Validate("paused", "ready",
                                new(PhysicalConfirmed: true, ManifestStable: true, PolicyAllowsDispatch: true));
                        if (!await session.Update("intent", new() { ["id"] = intent.Id, ["revision"] = expectedRevision, ["status"] = "paused" },
                            new() { ["status"] = target, ["revision"] = checked(expectedRevision + 1), ["updated_at"] = now,
                                ["lease_owner"] = null, ["lease_until"] = null, ["next_attempt_at"] = null }))
                            throw new StorageProcessingException("STORAGE_PROCESSING_REVISION_CONFLICT");
                        command.Status = allowed ? "accepted" : "paused";
                    }
                }
            }, cancellationToken);
    }

    /// <summary>Consulta habilitación y pausa actuales dentro de la transacción administrativa.</summary>
    /// <param name="session">Sesión del ámbito acreditado.</param>
    /// <param name="cabinet">Gabinete canónico.</param>
    /// <param name="dispatchEnabled">Gate de despacho del servidor.</param>
    /// <returns>True solo si gate y política efectiva permiten despachar; no evalúa permiso documental.</returns>
    private static async Task<bool> ConsultarDespachoPermitidoAsync(StorageProcessingStore.Session session, string cabinet, bool dispatchEnabled)
    {
        var basis = (await session.Rows<StorageProcessingPolicy>("policy", new() { ["cabinet"] = "" }, true, 1)).SingleOrDefault();
        var cabinetPolicy = (await session.Rows<StorageProcessingPolicy>("policy", new() { ["cabinet"] = cabinet }, true, 1)).SingleOrDefault();
        return dispatchEnabled && (cabinetPolicy?.Mode == "enabled" || (cabinetPolicy?.Mode ?? "inherit") == "inherit" && basis?.Mode == "enabled")
            && basis?.Paused != true && cabinetPolicy?.Paused != true;
    }


    /// <summary>Consulta un replay equivalente antes de verificar una versión física que pudo cambiar después de la aceptación original.</summary>
    /// <param name="scope">Ámbito acreditado del servidor.</param>
    /// <param name="cabinet">Gabinete canónico autorizado.</param>
    /// <param name="kind">Tipo de comando retry, backfill o resume.</param>
    /// <param name="targetId">Objetivo original del comando, null solo en backfill.</param>
    /// <param name="expectedRevision">Revisión incluida en el payload original.</param>
    /// <param name="idempotencyKey">Clave de repetición del cliente.</param>
    /// <param name="canonicalPayload">Payload funcional canónico a comparar.</param>
    /// <param name="cancellationToken">Cancelación de la consulta.</param>
    /// <returns>Comando equivalente o null; payload distinto produce conflicto sin mutación.</returns>
    public Task<StorageProcessingAdministrativeOperation?> ConsultarComandoEquivalenteAsync(StorageProcessingScope scope, string cabinet, string kind, long? targetId, long expectedRevision, string idempotencyKey, string canonicalPayload, CancellationToken cancellationToken = default)
    {
        if (!Regex.IsMatch(cabinet ?? "", @"\A[A-Za-z0-9_]{1,80}\z") || kind is not ("retry" or "backfill" or "resume")
            || kind == "backfill" && (targetId.HasValue || expectedRevision != 0)
            || kind != "backfill" && (targetId is null or <= 0 || expectedRevision <= 0))
            throw new StorageProcessingException("STORAGE_PROCESSING_OPERATION_INVALID");
        var target = targetId.HasValue ? StorageProcessingCanonicalIdentity.Number(targetId.Value) : "";
        var key = StorageProcessingCanonicalIdentity.Encode("storage-admin-command-key-v1", scope.ScopeKey, cabinet!, kind, target,
            StorageProcessingCanonicalIdentity.Required(idempotencyKey, 120)).Digest;
        var payload = StorageProcessingCanonicalIdentity.Encode("storage-admin-command-payload-v1", scope.ScopeKey, cabinet!, kind, target,
            StorageProcessingCanonicalIdentity.Number(expectedRevision), StorageProcessingCanonicalIdentity.Required(canonicalPayload, 16384)).CanonicalBase64;
        return store.Transaction(scope, session => ConsultarReplayAsync(session, key, cabinet!, payload), cancellationToken);
    }
}
