using MiApp.Models.Models.DocumentProcessing.IntegracionAlmacenamientoContextoSolicitud;

namespace MiApp.Repository.Repositorio.DocumentProcessing.IntegracionAlmacenamientoContextoSolicitud;

public interface IStorageProcessingBackfillRepository
{
    /// <summary>Conserva el alta idempotente histórica usando el núcleo transaccional compartido; no ejecuta el recorrido.</summary>
    /// <param name="cabinet">Identidad acreditada del gabinete.</param>
    /// <param name="idempotencyKey">Clave canónica de repetición del backfill.</param>
    /// <param name="batchSize">Tamaño de lote entre uno y cien.</param>
    /// <param name="actorId">Actor administrativo del servidor.</param>
    /// <param name="requestId">Correlación original.</param>
    /// <param name="token">Cancelación de la transacción.</param>
    /// <param name="initiallyPaused">Pausa inicial acorde a la política vigente.</param>
    /// <returns>Backfill existente equivalente o nuevo registro durable; conserva la firma StartAsync por compatibilidad.</returns>
    Task<StorageProcessingBackfill> StartAsync(StorageProcessingIdentity cabinet, string idempotencyKey, int batchSize, int actorId, string requestId, CancellationToken token = default, bool initiallyPaused = false);
    Task<StorageProcessingBackfill?> GetAsync(StorageProcessingScope scope, string cabinet, long id, CancellationToken token = default);
    Task<IReadOnlyList<StorageProcessingBackfill>> PageAsync(StorageProcessingScope scope, long afterId, int limit, CancellationToken token = default);
    Task<StorageProcessingBackfill?> ClaimAsync(StorageProcessingScope scope, long id, long revision, string owner, int leaseSeconds, CancellationToken token = default);
    Task<bool> RenewAsync(StorageProcessingScope scope, StorageProcessingBackfill claim, int leaseSeconds, CancellationToken token = default);
    Task<IReadOnlyList<long>> DocumentPageAsync(StorageProcessingScope scope, StorageProcessingBackfill claim, CancellationToken token = default);
    Task<bool> ApplyPageAsync(StorageProcessingScope scope, StorageProcessingBackfill claim, IReadOnlyList<StorageProcessingBackfillItem> items, CancellationToken token = default);
    Task<bool> ReleaseAsync(StorageProcessingScope scope, StorageProcessingBackfill claim, bool paused, string code, int retryAfterSeconds = 5, CancellationToken token = default);
    /// <summary>Conserva la reanudación histórica y su checkpoint mediante el núcleo transaccional compartido.</summary>
    /// <param name="scope">Base y ámbito del servidor.</param>
    /// <param name="cabinet">Gabinete canónico.</param>
    /// <param name="id">Backfill objetivo.</param>
    /// <param name="revision">Revisión esperada del backfill.</param>
    /// <param name="actorId">Actor administrativo.</param>
    /// <param name="requestId">Correlación de reanudación.</param>
    /// <param name="token">Cancelación de la transacción.</param>
    /// <returns>Registro existente reanudado o conflicto; conserva ResumeAsync por compatibilidad.</returns>
    Task<StorageProcessingBackfill> ResumeAsync(StorageProcessingScope scope, string cabinet, long id, long revision, int actorId, string requestId, CancellationToken token = default);
    /// <summary>Registra el backfill dentro de la transacción del comando sin crear otra conexión, cola ni checkpoint.</summary>
    /// <param name="session">Transacción prestada por el repositorio coordinador del comando.</param>
    /// <param name="cabinet">Identidad acreditada del gabinete.</param>
    /// <param name="idempotencyKey">Clave canónica de repetición del backfill.</param>
    /// <param name="batchSize">Tamaño de lote entre uno y cien.</param>
    /// <param name="actorId">Actor administrativo del servidor.</param>
    /// <param name="requestId">Correlación original.</param>
    /// <param name="token">Cancelación de la transacción.</param>
    /// <param name="initiallyPaused">Pausa inicial acorde a la política vigente.</param>
    /// <returns>Registro durable equivalente o nuevo, sujeto al commit/rollback del propietario de la sesión.</returns>
    Task<StorageProcessingBackfill> RegistrarBackfillEnTransaccionAsync(StorageProcessingStore.Session session, StorageProcessingIdentity cabinet, string idempotencyKey, int batchSize, int actorId, string requestId, CancellationToken token = default, bool initiallyPaused = false) => throw new NotSupportedException("STORAGE_PROCESSING_ENLISTED_BACKFILL_REQUIRED");

    /// <summary>Reanuda desde el checkpoint existente dentro del commit/rollback de la sesión del comando.</summary>
    /// <param name="session">Transacción prestada por el repositorio coordinador.</param>
    /// <param name="cabinet">Gabinete canónico.</param>
    /// <param name="id">Backfill objetivo.</param>
    /// <param name="revision">Revisión esperada del backfill.</param>
    /// <param name="actorId">Actor administrativo.</param>
    /// <param name="requestId">Correlación de reanudación.</param>
    /// <param name="token">Cancelación de la transacción.</param>
    /// <returns>Backfill reanudado o conflicto controlado sin reiniciar su avance.</returns>
    Task<StorageProcessingBackfill> ReanudarBackfillEnTransaccionAsync(StorageProcessingStore.Session session, string cabinet, long id, long revision, int actorId, string requestId, CancellationToken token = default) => throw new NotSupportedException("STORAGE_PROCESSING_ENLISTED_BACKFILL_REQUIRED");
}

public sealed class StorageProcessingBackfillRepository(StorageProcessingStore store, IStorageProcessingIntentRepository intents) : IStorageProcessingBackfillRepository
{
    private static async Task<StorageProcessingBackfill> Require(StorageProcessingStore.Session s, long id) =>
        (await s.Rows<StorageProcessingBackfill>("backfill", new() { ["id"] = id }, true, 1)).SingleOrDefault()
        ?? throw new StorageProcessingException("STORAGE_PROCESSING_BACKFILL_NOT_FOUND");
    private static bool Owned(StorageProcessingBackfill row, StorageProcessingBackfill claim, DateTime now) =>
        row.Status == "running" && row.Revision == claim.Revision && row.LeaseOwner == claim.LeaseOwner && row.LeaseUntil > now;

    /// <summary>Conserva el alta idempotente histórica usando el núcleo transaccional compartido; no ejecuta el recorrido.</summary>
    /// <param name="cabinet">Identidad acreditada del gabinete.</param>
    /// <param name="idempotencyKey">Clave canónica de repetición del backfill.</param>
    /// <param name="batchSize">Tamaño de lote entre uno y cien.</param>
    /// <param name="actorId">Actor administrativo del servidor.</param>
    /// <param name="requestId">Correlación original.</param>
    /// <param name="token">Cancelación de la transacción.</param>
    /// <param name="initiallyPaused">Pausa inicial acorde a la política vigente.</param>
    /// <returns>Backfill existente equivalente o nuevo registro durable; conserva la firma StartAsync por compatibilidad.</returns>
    public async Task<StorageProcessingBackfill> StartAsync(StorageProcessingIdentity cabinet, string idempotencyKey, int batchSize, int actorId, string requestId, CancellationToken token = default, bool initiallyPaused = false)
    {
        if (batchSize is < 1 or > 100 || actorId <= 0) throw new StorageProcessingException("STORAGE_PROCESSING_BACKFILL_INVALID");
        StorageProcessingCanonicalIdentity.Required(requestId, 120);
        var key = StorageProcessingCanonicalIdentity.Encode("storage-backfill-operation-v1", cabinet.Scope.ScopeKey, cabinet.Cabinet, "backfill", StorageProcessingCanonicalIdentity.Required(idempotencyKey, 120));
        var payload = StorageProcessingCanonicalIdentity.Encode("storage-backfill-payload-v1", cabinet.Scope.ScopeKey, cabinet.Cabinet, StorageProcessingCanonicalIdentity.Number(batchSize));
        async Task<StorageProcessingBackfill> Find() => await store.Transaction(cabinet.Scope, async s => {
            var row = (await s.Rows<StorageProcessingBackfill>("backfill", new() { ["operation_key"] = key.Digest }, true, 1)).SingleOrDefault()
                ?? throw new StorageProcessingException("STORAGE_PROCESSING_BACKFILL_CONFLICT");
            if (row.Cabinet != cabinet.Cabinet || row.CanonicalRequest != payload.CanonicalBase64) throw new StorageProcessingException("STORAGE_PROCESSING_BACKFILL_CONFLICT");
            return row;
        }, token);
        try {
            return await store.Transaction(cabinet.Scope, session => RegistrarBackfillEnTransaccionAsync(session, cabinet, idempotencyKey, batchSize, actorId, requestId, token, initiallyPaused), token);
        }
        catch (Exception error) when (StorageProcessingStore.IsDuplicate(error)) { return await Find(); }
    }

    public Task<StorageProcessingBackfill?> GetAsync(StorageProcessingScope scope, string cabinet, long id, CancellationToken token = default) =>
        store.Transaction(scope, async s => (await s.Rows<StorageProcessingBackfill>("backfill", new() { ["id"] = id, ["cabinet"] = cabinet }, limit: 1)).SingleOrDefault(), token);

    public Task<IReadOnlyList<StorageProcessingBackfill>> PageAsync(StorageProcessingScope scope, long afterId, int limit, CancellationToken token = default) =>
        store.Transaction<IReadOnlyList<StorageProcessingBackfill>>(scope, async s => await s.Rows<StorageProcessingBackfill>("backfill", new(), limit: limit, afterId: afterId,
            condition: "AND status IN ('accepted','running') AND (lease_until IS NULL OR lease_until<=@backfill_now) AND (next_attempt_at IS NULL OR next_attempt_at<=@backfill_now)",
            parameters: new() { ["backfill_now"] = await s.UtcNowAsync() }), token);

    public Task<StorageProcessingBackfill?> ClaimAsync(StorageProcessingScope scope, long id, long revision, string owner, int leaseSeconds, CancellationToken token = default)
    {
        StorageProcessingCanonicalIdentity.Required(owner, 120);
        if (leaseSeconds is < 10 or > 3600) throw new StorageProcessingException("STORAGE_PROCESSING_DISPATCH_OPTIONS_INVALID");
        return store.Transaction<StorageProcessingBackfill?>(scope, async s => {
            var row = await Require(s, id); var now = await s.UtcNowAsync();
            if (row.Revision != revision || row.Status is not ("accepted" or "running") || row.LeaseUntil > now || row.NextAttemptAt > now) return null;
            row.Revision = checked(row.Revision + 1); row.Attempts = checked(row.Attempts + 1); row.Status = "running";
            row.LeaseOwner = owner; row.LeaseUntil = now.AddSeconds(leaseSeconds);
            await s.Update("backfill", new() { ["id"] = id }, new() { ["revision"] = row.Revision, ["attempts"] = row.Attempts,
                ["status"] = row.Status, ["lease_owner"] = owner, ["lease_until"] = row.LeaseUntil, ["next_attempt_at"] = null, ["updated_at"] = now });
            return row;
        }, token);
    }

    public Task<bool> RenewAsync(StorageProcessingScope scope, StorageProcessingBackfill claim, int leaseSeconds, CancellationToken token = default)
    {
        if (leaseSeconds is < 10 or > 3600) throw new StorageProcessingException("STORAGE_PROCESSING_DISPATCH_OPTIONS_INVALID");
        return store.Transaction(scope, async s => {
            var row = await Require(s, claim.Id); var now = await s.UtcNowAsync();
            return Owned(row, claim, now) && await s.Update("backfill", new() { ["id"] = row.Id }, new() { ["lease_until"] = now.AddSeconds(leaseSeconds) });
        }, token);
    }

    public Task<IReadOnlyList<long>> DocumentPageAsync(StorageProcessingScope scope, StorageProcessingBackfill claim, CancellationToken token = default) =>
        store.Transaction<IReadOnlyList<long>>(scope, async s => {
            var row = await Require(s, claim.Id);
            if (!Owned(row, claim, await s.UtcNowAsync())) throw new StorageProcessingException("STORAGE_PROCESSING_LEASE_LOST");
            return await s.DocumentPage(new(scope, row.Cabinet, 1), row.LastDocumentId, row.UpperDocumentId, row.BatchSize);
        }, token);

    public Task<bool> ApplyPageAsync(StorageProcessingScope scope, StorageProcessingBackfill claim, IReadOnlyList<StorageProcessingBackfillItem> items, CancellationToken token = default) =>
        store.Transaction(scope, async s => {
            var row = await Require(s, claim.Id);
            if (!Owned(row, claim, await s.UtcNowAsync())) return false;
            if (items.Count > row.BatchSize || items.Any(i => i.DocumentId <= row.LastDocumentId || i.DocumentId > row.UpperDocumentId)
                || !items.Select(i => i.DocumentId).SequenceEqual(items.Select(i => i.DocumentId).Distinct().Order()))
                throw new StorageProcessingException("STORAGE_PROCESSING_BACKFILL_PAGE_INVALID");
            long admitted = 0, skipped = 0, failed = 0; string? lastError = row.LastErrorCode;
            foreach (var item in items) {
                token.ThrowIfCancellationRequested();
                if ((item.Skip ? 1 : 0) + (item.ErrorCode is null ? 0 : 1) + (item.Admission is null ? 0 : 1) != 1)
                    throw new StorageProcessingException("STORAGE_PROCESSING_BACKFILL_PAGE_INVALID");
                if (item.Skip) { skipped++; continue; }
                if (item.ErrorCode is not null) {
                    if (item.ErrorCode.Length > 100 || item.ErrorCode.Any(c => !(c is >= 'A' and <= 'Z' or >= '0' and <= '9' or '_')))
                        throw new StorageProcessingException("STORAGE_PROCESSING_ERROR_CODE_INVALID");
                    lastError = item.ErrorCode; failed++; continue;
                }
                var admission = item.Admission ?? throw new StorageProcessingException("STORAGE_PROCESSING_ADMISSION_INVALID");
                if (admission.Identity != new StorageProcessingIdentity(scope, row.Cabinet, item.DocumentId))
                    throw new StorageProcessingException("STORAGE_PROCESSING_JOB_IDENTITY_MISMATCH");
                if (!await s.DocumentExists(admission.Identity)) { failed++; lastError = "STORAGE_PROCESSING_DOCUMENT_DELETED"; continue; }
                await intents.RegisterEnlistedAsync(admission, row.RequestId, s.Connection, s.Transaction, token); admitted++;
            }
            var now = await s.UtcNowAsync();
            if (!Owned(row, claim, now)) throw new StorageProcessingException("STORAGE_PROCESSING_LEASE_LOST");
            var checkpoint = items.Count == 0 ? row.UpperDocumentId : items[^1].DocumentId;
            var complete = checkpoint >= row.UpperDocumentId;
            return await s.Update("backfill", new() { ["id"] = row.Id, ["revision"] = claim.Revision, ["lease_owner"] = claim.LeaseOwner! }, new() {
                ["last_document_id"] = checkpoint, ["processed_count"] = checked(row.ProcessedCount + admitted),
                ["skipped_count"] = checked(row.SkippedCount + skipped), ["failed_count"] = checked(row.FailedCount + failed),
                ["revision"] = checked(row.Revision + 1), ["status"] = complete ? "completed" : "running",
                ["attempts"] = 0,
                ["lease_owner"] = null, ["lease_until"] = null, ["last_error_code"] = lastError, ["updated_at"] = now, ["finished_at"] = complete ? now : null
            });
        }, token);

    public Task<bool> ReleaseAsync(StorageProcessingScope scope, StorageProcessingBackfill claim, bool paused, string code, int retryAfterSeconds = 5, CancellationToken token = default)
    {
        if (retryAfterSeconds is < 1 or > 3600 || code.Length > 100 || code.Any(c => !(c is >= 'A' and <= 'Z' or >= '0' and <= '9' or '_')))
            throw new StorageProcessingException("STORAGE_PROCESSING_BACKFILL_INVALID");
        return store.Transaction(scope, async s => {
            var row = await Require(s, claim.Id); var now = await s.UtcNowAsync();
            return Owned(row, claim, now) && await s.Update("backfill", new() { ["id"] = row.Id }, new() {
                ["status"] = paused ? "paused" : "running", ["revision"] = checked(row.Revision + 1), ["lease_owner"] = null, ["lease_until"] = null,
                ["next_attempt_at"] = paused ? null : now.AddSeconds(retryAfterSeconds), ["last_error_code"] = code, ["updated_at"] = now
            });
        }, token);
    }

    /// <summary>Conserva la reanudación histórica y su checkpoint mediante el núcleo transaccional compartido.</summary>
    /// <param name="scope">Base y ámbito del servidor.</param>
    /// <param name="cabinet">Gabinete canónico.</param>
    /// <param name="id">Backfill objetivo.</param>
    /// <param name="revision">Revisión esperada del backfill.</param>
    /// <param name="actorId">Actor administrativo.</param>
    /// <param name="requestId">Correlación de reanudación.</param>
    /// <param name="token">Cancelación de la transacción.</param>
    /// <returns>Registro existente reanudado o conflicto; conserva ResumeAsync por compatibilidad.</returns>
    public Task<StorageProcessingBackfill> ResumeAsync(StorageProcessingScope scope, string cabinet, long id, long revision, int actorId, string requestId, CancellationToken token = default)
    {
        if (actorId <= 0) throw new StorageProcessingException("STORAGE_PROCESSING_BACKFILL_INVALID");
        StorageProcessingCanonicalIdentity.Required(requestId, 120);
        return store.Transaction(scope, session => ReanudarBackfillEnTransaccionAsync(session, cabinet, id, revision, actorId, requestId, token), token);
    }
    /// <summary>Registra el backfill dentro de la transacción del comando sin crear otra conexión, cola ni checkpoint.</summary>
    /// <param name="session">Transacción prestada por el repositorio coordinador del comando.</param>
    /// <param name="cabinet">Identidad acreditada del gabinete.</param>
    /// <param name="idempotencyKey">Clave canónica de repetición del backfill.</param>
    /// <param name="batchSize">Tamaño de lote entre uno y cien.</param>
    /// <param name="actorId">Actor administrativo del servidor.</param>
    /// <param name="requestId">Correlación original.</param>
    /// <param name="token">Cancelación de la transacción.</param>
    /// <param name="initiallyPaused">Pausa inicial acorde a la política vigente.</param>
    /// <returns>Registro durable equivalente o nuevo, sujeto al commit/rollback del propietario de la sesión.</returns>
    public async Task<StorageProcessingBackfill> RegistrarBackfillEnTransaccionAsync(StorageProcessingStore.Session session, StorageProcessingIdentity cabinet, string idempotencyKey, int batchSize, int actorId, string requestId, CancellationToken token = default, bool initiallyPaused = false)
    {
        token.ThrowIfCancellationRequested();
        if (batchSize is < 1 or > 100 || actorId <= 0) throw new StorageProcessingException("STORAGE_PROCESSING_BACKFILL_INVALID");
        StorageProcessingCanonicalIdentity.Required(requestId, 120);
        var key = StorageProcessingCanonicalIdentity.Encode("storage-backfill-operation-v1", cabinet.Scope.ScopeKey, cabinet.Cabinet, "backfill", StorageProcessingCanonicalIdentity.Required(idempotencyKey, 120));
        var payload = StorageProcessingCanonicalIdentity.Encode("storage-backfill-payload-v1", cabinet.Scope.ScopeKey, cabinet.Cabinet, StorageProcessingCanonicalIdentity.Number(batchSize));

                var previous = (await session.Rows<StorageProcessingBackfill>("backfill", new() { ["operation_key"] = key.Digest }, true, 1)).SingleOrDefault();
                if (previous is not null) {
                    if (previous.Cabinet != cabinet.Cabinet || previous.CanonicalRequest != payload.CanonicalBase64) throw new StorageProcessingException("STORAGE_PROCESSING_BACKFILL_CONFLICT");
                    return previous;
                }
                var upper = await session.MaximumDocumentId(cabinet); var now = await session.UtcNowAsync();
                var row = new StorageProcessingBackfill { OperationKey = key.Digest, CanonicalRequest = payload.CanonicalBase64,
                    ScopeKey = cabinet.Scope.ScopeKey, Cabinet = cabinet.Cabinet, UpperDocumentId = upper, BatchSize = batchSize,
                    ActorId = actorId, RequestId = requestId, CreatedAt = now, Status = upper == 0 ? "completed" : initiallyPaused ? "paused" : "accepted", FinishedAt = upper == 0 ? now : null };
                row.Id = await session.Insert("backfill", row); return row;

    }

    /// <summary>Reanuda desde el checkpoint existente dentro del commit/rollback de la sesión del comando.</summary>
    /// <param name="session">Transacción prestada por el repositorio coordinador.</param>
    /// <param name="cabinet">Gabinete canónico.</param>
    /// <param name="id">Backfill objetivo.</param>
    /// <param name="revision">Revisión esperada del backfill.</param>
    /// <param name="actorId">Actor administrativo.</param>
    /// <param name="requestId">Correlación de reanudación.</param>
    /// <param name="token">Cancelación de la transacción.</param>
    /// <returns>Backfill reanudado o conflicto controlado sin reiniciar su avance.</returns>
    public async Task<StorageProcessingBackfill> ReanudarBackfillEnTransaccionAsync(StorageProcessingStore.Session session, string cabinet, long id, long revision, int actorId, string requestId, CancellationToken token = default)
    {
        token.ThrowIfCancellationRequested();
        if (actorId <= 0) throw new StorageProcessingException("STORAGE_PROCESSING_BACKFILL_INVALID");
        StorageProcessingCanonicalIdentity.Required(requestId, 120);

            var row = await Require(session, id);
            if (row.Cabinet != cabinet) throw new StorageProcessingException("STORAGE_PROCESSING_BACKFILL_NOT_FOUND");
            if (row.Status == "accepted" && row.Revision == revision + 1 && row.ActorId == actorId) return row;
            if (row.Revision != revision || row.Status is not ("paused" or "failed")) throw new StorageProcessingException("STORAGE_PROCESSING_REVISION_CONFLICT");
            var now = await session.UtcNowAsync();
            await session.Update("backfill", new() { ["id"] = id, ["revision"] = revision }, new() {
                ["status"] = "accepted", ["revision"] = checked(revision + 1), ["actor_id"] = actorId, ["request_id"] = requestId,
                ["attempts"] = 0,
                ["lease_owner"] = null, ["lease_until"] = null, ["next_attempt_at"] = null, ["last_error_code"] = null, ["updated_at"] = now
            });
            return await Require(session, id);

    }
}
