using System.Text.Json;
using MiApp.Models.Models.DocumentProcessing.Core;
using MiApp.Models.Models.DocumentProcessing.Ocr;
using MiApp.Models.Models.DocumentProcessing.Office;
using MiApp.Models.Models.DocumentProcessing.IntegracionAlmacenamientoContextoSolicitud;

namespace MiApp.Repository.Repositorio.DocumentProcessing.IntegracionAlmacenamientoContextoSolicitud;

public interface IStorageProcessingDispatchRepository
{
    Task<IReadOnlyList<StorageProcessingIntent>> PageAsync(StorageProcessingScope scope, long afterId, int limit, CancellationToken token = default);
    Task<StorageProcessingClaim?> ClaimAsync(StorageProcessingIdentity identity, long id, long revision, StorageProcessingEffectivePolicy policy,
        string owner, int leaseSeconds, int maxConcurrentDocuments, CancellationToken token = default);
    Task<bool> RenewAsync(StorageProcessingClaim claim, int leaseSeconds, CancellationToken token = default);
    Task<int> ConsecutiveFailuresAsync(StorageProcessingIdentity identity, long intentId, int limit, CancellationToken token = default);
    /// <summary>Reintenta un hijo fallido recuperable tras validar lease, política y cupo; una solicitud administrativa habilita un intento explícito sin borrar el historial.</summary>
    /// <param name="claim">Claim vigente del dispatcher.</param>
    /// <param name="fileId">Archivo del manifiesto que produjo el hijo.</param>
    /// <param name="maxAttempts">Límite de reintentos automáticos; un comando manual permite un intento adicional.</param>
    /// <param name="maxBackoffSeconds">Espera máxima entre reintentos automáticos.</param>
    /// <param name="token">Cancelación de la transacción.</param>
    /// <returns>Estado de espera, pausa, aceptación o no recuperable; conserva los jobs originales y su contador de intentos.</returns>
    Task<StorageProcessingRetry> RetryFailedChildAsync(StorageProcessingClaim claim, long fileId, int maxAttempts, int maxBackoffSeconds, CancellationToken token = default);
    Task<bool> ReleaseAsync(StorageProcessingClaim claim, string? finalState = null, string? errorCode = null,
        DateTime? nextAttemptAt = null, CancellationToken token = default, int? retryAfterSeconds = null);
    Task<IReadOnlyList<StorageProcessingManifestFile>> FilePageAsync(StorageProcessingIdentity identity, long intentId, long afterId, int limit, CancellationToken token = default);
    Task<StorageProcessingDispatch?> GetAsync(StorageProcessingIdentity identity, long intentId, long fileId, CancellationToken token = default);
    Task<StorageProcessingDispatch> CreateAsync(StorageProcessingClaim claim, StorageProcessingManifestFile file, DocumentProcessingJob parent,
        OcrJob? ocr, OfficeJob? office, CancellationToken token = default);
}

public sealed class StorageProcessingDispatchRepository(StorageProcessingStore store) : IStorageProcessingDispatchRepository
{
    public sealed class CountRow { public long Value { get; set; } }

    /// <summary>Reintenta un hijo fallido recuperable tras validar lease, política y cupo; una solicitud administrativa habilita un intento explícito sin borrar el historial.</summary>
    /// <param name="claim">Claim vigente del dispatcher.</param>
    /// <param name="fileId">Archivo del manifiesto que produjo el hijo.</param>
    /// <param name="maxAttempts">Límite de reintentos automáticos; un comando manual permite un intento adicional.</param>
    /// <param name="maxBackoffSeconds">Espera máxima entre reintentos automáticos.</param>
    /// <param name="token">Cancelación de la transacción.</param>
    /// <returns>Estado de espera, pausa, aceptación o no recuperable; conserva los jobs originales y su contador de intentos.</returns>
    public Task<StorageProcessingRetry> RetryFailedChildAsync(StorageProcessingClaim claim, long fileId, int maxAttempts, int maxBackoffSeconds, CancellationToken token = default)
    {
        if (maxAttempts is < 1 or > 100 || maxBackoffSeconds is < 1 or > 3600) throw new StorageProcessingException("STORAGE_PROCESSING_DISPATCH_OPTIONS_INVALID");
        return store.Transaction(claim.Identity.Scope, async s => {
            var (profile, engine) = await LockProfile(s, claim.Intent.ProfileKey);
            var matches = await PolicyMatches(s, claim.Identity, claim.Policy, profile, engine);
            var row = await Intent(s, claim.Identity, claim.Intent.Id);
            var now = await s.UtcNowAsync(); RequireOwner(row, claim, now);
            var dispatch = (await s.Rows<StorageProcessingDispatch>("dispatch", new() { ["intent_id"] = row.Id, ["manifest_file_id"] = fileId }, true, 1)).SingleOrDefault();
            if (dispatch?.DocprocJobId is null) return new StorageProcessingRetry("not_retryable");
            string table; long childId; long? profileId; int attempts; string? code; string status;
            if (dispatch.OcrJobId.HasValue) {
                table = "ra_ocr_job"; childId = dispatch.OcrJobId.Value;
                var child = (await s.Rows<OcrJob>(table, new() { ["id"] = childId }, true, 1)).Single();
                attempts = child.AttemptCount; code = child.ErrorCode; status = child.Status; profileId = child.ProfileConfigId;
            }
            else if (dispatch.OfficeJobId.HasValue) {
                table = "ra_office_job"; childId = dispatch.OfficeJobId.Value;
                var child = (await s.Rows<OfficeJob>(table, new() { ["id"] = childId }, true, 1)).Single();
                attempts = child.AttemptCount; code = child.ErrorCode; status = child.Status; profileId = child.ProfileConfigId;
            }
            else return new StorageProcessingRetry("not_retryable");
            if (status != "failed" || (attempts >= maxAttempts && dispatch.Status != "retry_requested") || code is not ("CTX_HIST_OCR_TIMEOUT" or "OCR_TIMEOUT" or "OCR_JOB_TIMEOUT" or "OFFICE_CONVERSION_TIMEOUT" or "OFFICE_PROVIDER_TIMEOUT" or "OFFICE_WORKER_TIMEOUT"))
                return new StorageProcessingRetry("not_retryable");
            if (!claim.CanCreateJobs || !matches || !profile.IsActive || !engine.IsActive)
                return new StorageProcessingRetry("paused", 5);
            var capacity = engine.MaxParallelJobs;
            if (table == "ra_office_job") {
                var officeProfile = (await s.Rows<OfficeProfileConfig>("ra_office_profile_config", new() { ["id"] = profileId! }, true, 1)).Single();
                var officeEngine = (await s.Rows<OfficeEngineConfig>("ra_office_engine_config", new() { ["id"] = officeProfile.EngineConfigId }, true, 1)).Single();
                if (!officeProfile.IsActive || !officeEngine.IsActive) return new StorageProcessingRetry("paused", 5);
                capacity = officeEngine.MaxParallelJobs;
            }
            if (dispatch.Status is not ("retry_waiting" or "retry_requested")) {
                var delay = Math.Min(maxBackoffSeconds, 1 << Math.Min(Math.Max(1, attempts), 20));
                await s.Update("dispatch", new() { ["id"] = dispatch.Id }, new() { ["status"] = "retry_waiting", ["revision"] = checked(dispatch.Revision + 1) }, scoped: false);
                // Commit the due date with the waiting state. A crash before
                // Release cannot make another owner retry the child early.
                await s.Update("intent", IdentityFilter(claim.Identity, row.Id), new() { ["next_attempt_at"] = now.AddSeconds(delay) });
                return new StorageProcessingRetry("waiting", delay);
            }
            if (row.NextAttemptAt > now)
                return new StorageProcessingRetry("waiting", Math.Max(1, (int)Math.Ceiling((row.NextAttemptAt.Value - now).TotalSeconds)));
            var occupied = (await s.Rows<CountRow>(table, new() { ["profile_config_id"] = profileId! }, limit: 1,
                condition: "AND status IN ('queued','processing','retry_pending')", select: "COUNT(*) AS Value")).Single().Value;
            if (occupied >= capacity) return new StorageProcessingRetry("paused", 5);
            await s.Update(table, new() { ["id"] = childId, ["status"] = "failed" }, new() {
                ["status"] = "retry_pending", ["error_code"] = null, ["error_message"] = null, ["finished_at"] = null
            }, scoped: false);
            await s.Update("ra_docproc_job", new() { ["id"] = dispatch.DocprocJobId.Value }, new() {
                ["status"] = "retry_pending", ["error_code"] = null, ["error_message"] = null, ["finished_at"] = null
            }, scoped: false);
            await s.Update("dispatch", new() { ["id"] = dispatch.Id }, new() { ["status"] = "queued", ["revision"] = checked(dispatch.Revision + 1) }, scoped: false);
            return new StorageProcessingRetry("retry_pending");
        }, token);
    }
    private static Dictionary<string, object> IdentityFilter(StorageProcessingIdentity identity, long id) =>
        new() { ["id"] = id, ["cabinet"] = identity.Cabinet, ["document_id"] = identity.DocumentId };

    private static async Task<StorageProcessingIntent> Intent(StorageProcessingStore.Session s, StorageProcessingIdentity identity, long id) =>
        (await s.Rows<StorageProcessingIntent>("intent", IdentityFilter(identity, id), true, 1)).SingleOrDefault()
        ?? throw new StorageProcessingException("STORAGE_PROCESSING_INTENT_NOT_FOUND");

    private static void RequireOwner(StorageProcessingIntent row, StorageProcessingClaim claim, DateTime now)
    {
        if (row.Revision != claim.Revision || row.LeaseOwner != claim.Owner || !row.LeaseUntil.HasValue || row.LeaseUntil <= now
            || row.Status is not ("ready" or "paused" or "dispatched"))
            throw new StorageProcessingException("STORAGE_PROCESSING_LEASE_LOST");
    }

    // All dispatch acquisitions lock the same configured profile first. Unlike a
    // missing base-policy row this exists even for cabinet-only enablement.
    private static async Task<(OcrProfileConfig Profile, OcrEngineConfig Engine)> LockProfile(StorageProcessingStore.Session s, string profileKey)
    {
        var profile = (await s.Rows<OcrProfileConfig>("ra_ocr_profile_config", new() { ["profile_key"] = profileKey }, true, 1)).SingleOrDefault()
            ?? throw new StorageProcessingException("STORAGE_PROCESSING_PROFILE_INVALID");
        var engine = (await s.Rows<OcrEngineConfig>("ra_ocr_engine_config", new() { ["id"] = profile.EngineConfigId }, true, 1)).SingleOrDefault()
            ?? throw new StorageProcessingException("STORAGE_PROCESSING_PROFILE_INVALID");
        return (profile, engine);
    }

    private static async Task<bool> PolicyMatches(StorageProcessingStore.Session s, StorageProcessingIdentity identity,
        StorageProcessingEffectivePolicy effective, OcrProfileConfig profile, OcrEngineConfig engine, bool forReconciliation = false)
    {
        var basis = (await s.Rows<StorageProcessingPolicy>("policy", new() { ["cabinet"] = "" }, true, 1)).SingleOrDefault();
        var cabinet = (await s.Rows<StorageProcessingPolicy>("policy", new() { ["cabinet"] = identity.Cabinet }, true, 1)).SingleOrDefault();
        if ((basis?.Revision ?? 0) != effective.BaseRevision || (cabinet?.Revision ?? 0) != effective.CabinetRevision) return false;
        var enabled = cabinet?.Mode == "enabled" || (cabinet?.Mode ?? "inherit") == "inherit" && basis?.Mode == "enabled";
        var paused = basis?.Paused == true || cabinet?.Paused == true;
        if (enabled != effective.Enabled || paused != effective.Paused) return false;
        if (!effective.CanDispatch || forReconciliation) return true;
        static T? Min<T>(T? first, T? second) where T : struct, IComparable<T> => !first.HasValue ? second : !second.HasValue ? first : first.Value.CompareTo(second.Value) <= 0 ? first : second;
        var bytes = Min(Min(basis?.MaxBytes, cabinet?.MaxBytes), profile.MaxFileBytes);
        var pages = Min(Min(basis?.MaxPages, cabinet?.MaxPages), profile.MaxPages);
        return bytes == effective.MaxBytes && pages == effective.MaxPages
            && (cabinet?.ProfileKey ?? basis?.ProfileKey) == profile.ProfileKey
            && effective.ProfileKey == profile.ProfileKey
            && effective.ProfileVersion == StorageProcessingCanonicalIdentity.ProfileVersion(profile, engine, effective.MaxBytes, effective.MaxPages);
    }

    public Task<IReadOnlyList<StorageProcessingIntent>> PageAsync(StorageProcessingScope scope, long afterId, int limit, CancellationToken token = default) =>
        store.Transaction<IReadOnlyList<StorageProcessingIntent>>(scope, async s => await s.Rows<StorageProcessingIntent>("intent", new(),
            limit: limit, afterId: afterId, condition: "AND (status IN ('ready','paused','dispatched') OR (status='failed' AND next_attempt_at IS NOT NULL)) "
                + "AND (next_attempt_at IS NULL OR next_attempt_at<=@dispatch_now) AND (lease_until IS NULL OR lease_until<=@dispatch_now)",
            parameters: new() { ["dispatch_now"] = await s.UtcNowAsync() }), token);

    /// <summary>Adquiere el lease del dispatcher y recupera estado dispatched cuando ya existen jobs confirmados, sin duplicarlos.</summary>
    /// <param name="identity">Identidad del documento en el ámbito acreditado.</param>
    /// <param name="id">Intención candidata que se vuelve a bloquear y comprobar.</param>
    /// <param name="revision">Revisión observada antes de adquirir el lease.</param>
    /// <param name="policy">Política efectiva que se contrasta con configuración bloqueada.</param>
    /// <param name="owner">Propietario nuevo y único del lease.</param>
    /// <param name="leaseSeconds">Caducidad del lease entre diez y3600 segundos.</param>
    /// <param name="maxConcurrentDocuments">Cupo máximo de documentos compatible con el motor.</param>
    /// <param name="token">Cancelación de la transacción.</param>
    /// <returns>Claim adquirido o null ante carrera, cupo, revisión, lease o política incompatibles; conserva jobs y snapshots existentes.</returns>
    /// <remarks>ClaimAsync conserva el contrato público utilizado por el dispatcher existente.</remarks>
    public Task<StorageProcessingClaim?> ClaimAsync(StorageProcessingIdentity identity, long id, long revision, StorageProcessingEffectivePolicy policy,
        string owner, int leaseSeconds, int maxConcurrentDocuments, CancellationToken token = default)
    {
        StorageProcessingCanonicalIdentity.Required(owner, 120);
        if (leaseSeconds is < 10 or > 3600 || maxConcurrentDocuments is < 1 or > 1000)
            throw new StorageProcessingException("STORAGE_PROCESSING_DISPATCH_OPTIONS_INVALID");
        return store.Transaction<StorageProcessingClaim?>(identity.Scope, async s => {
            // A first unlocked read only selects the immutable profile key; identity
            // and revision are rechecked after acquiring locks in canonical order.
            var candidate = (await s.Rows<StorageProcessingIntent>("intent", IdentityFilter(identity, id), limit: 1)).SingleOrDefault();
            if (candidate is null) return null;
            var (profile, engine) = await LockProfile(s, candidate.ProfileKey);
            var matches = await PolicyMatches(s, identity, policy, profile, engine, candidate.Status == "dispatched");
            var row = await Intent(s, identity, id);
            var now = await s.UtcNowAsync();
            if (!matches || row.Revision != revision || row.ManifestId is null || row.CanonicalIdentity is null
                || row.LeaseUntil > now || row.NextAttemptAt > now
                || row.Status is not ("ready" or "paused" or "dispatched" or "failed")) return null;
            if (row.Status == "failed" && row.NextAttemptAt is null) return null;
            var canCreate = policy.CanDispatch && profile.IsActive && engine.IsActive && engine.MaxParallelJobs > 0
                && row.ProfileKey == policy.ProfileKey && row.ProfileVersion == policy.ProfileVersion
                && await PolicyMatches(s, identity, policy, profile, engine);
            if (row.Status != "dispatched" && !canCreate) {
                if (row.Status is "ready" or "failed")
                    await s.Update("intent", IdentityFilter(identity, id), new() { ["status"] = "paused", ["revision"] = checked(row.Revision + 1), ["next_attempt_at"] = null, ["updated_at"] = now });
                return null;
            }
            var cap = Math.Min(maxConcurrentDocuments, Math.Max(1, engine.MaxParallelJobs));
            // Each document has at most one active child; dispatched documents
            // retain their slot even when the coordinator lease expires.
            var active = (await s.Rows<CountRow>("intent", new() { ["scope_key"] = identity.Scope.ScopeKey, ["profile_key"] = row.ProfileKey },
                limit: 1, condition: "AND id<>@dispatch_id AND (status='dispatched' OR (status IN ('ready','paused') AND lease_until>@dispatch_now))",
                parameters: new() { ["dispatch_id"] = id, ["dispatch_now"] = now }, select: "COUNT(*) AS Value")).Single().Value;
            if (row.Status != "dispatched" && active >= cap) return null;
            var oldAttempts = await s.Rows<StorageProcessingDispatchAttempt>("dispatch_attempt", new() { ["intent_id"] = id, ["status"] = "running" }, true, 1000);
            foreach (var old in oldAttempts)
                await s.Update("dispatch_attempt", new() { ["id"] = old.Id, ["status"] = "running" }, new() { ["status"] = "expired", ["finished_at"] = now });
            var targetState = row.Status == "dispatched" ? "dispatched" : "ready";
            if (canCreate && targetState == "ready") {
                var committed = (await s.Rows<CountRow>("dispatch", new() { ["intent_id"] = id }, limit: 1,
                    condition: "AND docproc_job_id IS NOT NULL", select: "COUNT(*) AS Value")).Single().Value;
                if (committed > 0) {
                    var context = new StorageProcessingTransitionContext(PhysicalConfirmed: true, ManifestStable: true,
                        PolicyAllowsDispatch: true, HasJobs: true, RetryableFailure: row.Status == "failed");
                    if (row.Status != "ready") StorageProcessingIntentStateMachine.Validate(row.Status, "ready", context);
                    StorageProcessingIntentStateMachine.Validate("ready", "dispatched", context);
                    targetState = "dispatched";
                }
            }
            row.Revision = checked(row.Revision + 1);
            row.Attempts = checked(row.Attempts + 1);
            row.LeaseOwner = owner; row.LeaseUntil = now.AddSeconds(leaseSeconds);
            row.Status = targetState;
            if (!await s.Update("intent", IdentityFilter(identity, id), new() {
                ["revision"] = row.Revision, ["attempts"] = row.Attempts, ["lease_owner"] = owner,
                ["lease_until"] = row.LeaseUntil, ["status"] = row.Status, ["next_attempt_at"] = null, ["updated_at"] = now
            })) throw new StorageProcessingException("STORAGE_PROCESSING_REVISION_CONFLICT");
            var attempt = new StorageProcessingDispatchAttempt {
                IntentId = id, AttemptNumber = row.Attempts, ScopeKey = identity.Scope.ScopeKey, ProfileKey = row.ProfileKey,
                Owner = owner, ClaimRevision = row.Revision, LeaseUntil = row.LeaseUntil.Value, RequestId = row.RequestId,
                EffectivePolicySnapshot = JsonSerializer.Serialize(new { Version = 1, Policy = policy }), StartedAt = now
            };
            attempt.Id = await s.Insert("dispatch_attempt", attempt);
            return new(identity, row, policy, owner, row.Revision, attempt.Id, cap, canCreate);
        }, token);
    }

    public Task<bool> RenewAsync(StorageProcessingClaim claim, int leaseSeconds, CancellationToken token = default)
    {
        if (leaseSeconds is < 10 or > 3600) throw new StorageProcessingException("STORAGE_PROCESSING_DISPATCH_OPTIONS_INVALID");
        return store.Transaction(claim.Identity.Scope, async s => {
            var row = await Intent(s, claim.Identity, claim.Intent.Id);
            var now = await s.UtcNowAsync();
            if (row.Revision != claim.Revision || row.LeaseOwner != claim.Owner || row.LeaseUntil <= now || row.LeaseUntil is null) return false;
            var until = now.AddSeconds(leaseSeconds);
            await s.Update("dispatch_attempt", new() { ["id"] = claim.AttemptId, ["owner"] = claim.Owner, ["claim_revision"] = claim.Revision, ["status"] = "running" }, new() { ["lease_until"] = until });
            return await s.Update("intent", IdentityFilter(claim.Identity, row.Id), new() { ["lease_until"] = until });
        }, token);
    }

    public Task<int> ConsecutiveFailuresAsync(StorageProcessingIdentity identity, long intentId, int limit, CancellationToken token = default)
    {
        if (limit is < 1 or > 100) throw new StorageProcessingException("STORAGE_PROCESSING_LIMIT_INVALID");
        return store.Transaction(identity.Scope, async s => {
            await Intent(s, identity, intentId);
            var history = await s.Rows<StorageProcessingDispatchAttempt>("dispatch_attempt", new() { ["intent_id"] = intentId },
                descending: true, limit: limit + 1);
            return history.Where(x => x.Status != "running").TakeWhile(x => x.Status == "failed").Take(limit).Count();
        }, token);
    }

    public Task<bool> ReleaseAsync(StorageProcessingClaim claim, string? finalState = null, string? errorCode = null,
        DateTime? nextAttemptAt = null, CancellationToken token = default, int? retryAfterSeconds = null) => store.Transaction(claim.Identity.Scope, async s => {
            var row = await Intent(s, claim.Identity, claim.Intent.Id);
            var now = await s.UtcNowAsync();
            if (retryAfterSeconds is < 1 or > 3600) throw new StorageProcessingException("STORAGE_PROCESSING_DISPATCH_OPTIONS_INVALID");
            if (retryAfterSeconds.HasValue) nextAttemptAt = now.AddSeconds(retryAfterSeconds.Value);
            if (row.Revision != claim.Revision || row.LeaseOwner != claim.Owner || row.LeaseUntil <= now || row.LeaseUntil is null) return false;
            if (errorCode is not null && (errorCode.Length > 100 || errorCode.Any(c => !(c is >= 'A' and <= 'Z' or >= '0' and <= '9' or '_'))))
                throw new StorageProcessingException("STORAGE_PROCESSING_ERROR_CODE_INVALID");
            var target = finalState ?? row.Status;
            if (target == "failed" && errorCode is null) throw new StorageProcessingException("STORAGE_PROCESSING_FAILURE_CAUSE_REQUIRED");
            if (target != row.Status)
                StorageProcessingIntentStateMachine.Validate(row.Status, target,
                    new(AllFilesComplete: target == "completed", VersionReplaced: target == "obsolete", FailureDetected: target == "failed"));
            await s.Update("dispatch_attempt", new() { ["id"] = claim.AttemptId, ["status"] = "running", ["owner"] = claim.Owner, ["claim_revision"] = claim.Revision },
                new() { ["status"] = errorCode == "STORAGE_PROCESSING_SHUTDOWN" ? "cancelled" : errorCode is null ? "completed" : "failed", ["last_error_code"] = errorCode, ["finished_at"] = now });
            return await s.Update("intent", IdentityFilter(claim.Identity, row.Id), new() {
                ["status"] = target, ["lease_owner"] = null, ["lease_until"] = null,
                ["revision"] = checked(row.Revision + 1), ["next_attempt_at"] = nextAttemptAt,
                ["last_error_code"] = errorCode, ["updated_at"] = now
            });
        }, token);

    public Task<IReadOnlyList<StorageProcessingManifestFile>> FilePageAsync(StorageProcessingIdentity identity, long intentId, long afterId, int limit, CancellationToken token = default) =>
        store.Transaction<IReadOnlyList<StorageProcessingManifestFile>>(identity.Scope, async s => {
            var row = await Intent(s, identity, intentId);
            if (row.ManifestId is null) throw new StorageProcessingException("STORAGE_PROCESSING_MANIFEST_REQUIRED");
            return await s.Rows<StorageProcessingManifestFile>("manifest_file", new() { ["manifest_id"] = row.ManifestId.Value }, limit: limit, afterId: afterId);
        }, token);

    public Task<StorageProcessingDispatch?> GetAsync(StorageProcessingIdentity identity, long intentId, long fileId, CancellationToken token = default) =>
        store.Transaction(identity.Scope, async s => {
            await Intent(s, identity, intentId);
            return (await s.Rows<StorageProcessingDispatch>("dispatch", new() { ["intent_id"] = intentId, ["manifest_file_id"] = fileId }, limit: 1)).SingleOrDefault();
        }, token);

    public Task<StorageProcessingDispatch> CreateAsync(StorageProcessingClaim claim, StorageProcessingManifestFile file, DocumentProcessingJob parent,
        OcrJob? ocr, OfficeJob? office, CancellationToken token = default) => store.Transaction(claim.Identity.Scope, async s => {
            var (profile, engine) = await LockProfile(s, claim.Intent.ProfileKey);
            var policyMatches = await PolicyMatches(s, claim.Identity, claim.Policy, profile, engine);
            var row = await Intent(s, claim.Identity, claim.Intent.Id);
            RequireOwner(row, claim, await s.UtcNowAsync());
            var currentFile = (await s.Rows<StorageProcessingManifestFile>("manifest_file", new() { ["id"] = file.Id, ["manifest_id"] = row.ManifestId!.Value }, true, 1)).SingleOrDefault()
                ?? throw new StorageProcessingException("STORAGE_PROCESSING_FILE_NOT_FOUND");
            var key = StorageProcessingDispatchIdentity.ForFile(row, currentFile);
            StorageProcessingCanonicalIdentity.RequireEquivalent(key, StorageProcessingDispatchIdentity.ForFile(row, file));
            var existing = (await s.Rows<StorageProcessingDispatch>("dispatch", new() { ["intent_id"] = row.Id, ["manifest_file_id"] = file.Id }, true, 1)).SingleOrDefault();
            if (existing is not null) {
                StorageProcessingCanonicalIdentity.RequireEquivalent(key, new(existing.DispatchKey, existing.CanonicalIdentity));
                if (existing.ProcessorType != parent.ProcessorType.ToLowerInvariant()) throw new StorageProcessingException("STORAGE_PROCESSING_IDENTITY_CONFLICT");
                return existing;
            }
            if (!policyMatches || !claim.Policy.CanDispatch || !claim.CanCreateJobs || !profile.IsActive || !engine.IsActive)
                throw new StorageProcessingException("STORAGE_PROCESSING_POLICY_CHANGED");
            if (parent.StoredAlias != claim.Identity.Scope.Alias || parent.StoredGabinete != claim.Identity.Cabinet
                || parent.StoredIdDocumento != claim.Identity.DocumentId || parent.InputFileHash != file.FileHash || parent.InputFileSizeBytes != file.SizeBytes)
                throw new StorageProcessingException("STORAGE_PROCESSING_JOB_IDENTITY_MISMATCH");
            if (ocr is not null && office is not null || parent.ProcessorType is not ("OCR" or "OFFICE" or "UNSUPPORTED")
                || (parent.ProcessorType == "OCR") != (ocr is not null) || (parent.ProcessorType == "OFFICE") != (office is not null))
                throw new StorageProcessingException("STORAGE_PROCESSING_PROCESSOR_INVALID");
            // Serialize per-document children: do not enqueue another while one is active.
            var active = (await s.Rows<CountRow>("dispatch", new() { ["intent_id"] = row.Id }, limit: 1,
                condition: "AND EXISTS (SELECT 1 FROM ra_docproc_job j WHERE j.id=ra_docproc_storage_dispatch.docproc_job_id AND j.status IN ('queued','processing','retry_pending'))",
                select: "COUNT(*) AS Value")).Single().Value;
            if (active > 0) throw new StorageProcessingException("STORAGE_PROCESSING_DOCUMENT_BUSY");
            if (ocr is not null) {
                if (ocr.ProfileConfigId != profile.Id) throw new StorageProcessingException("STORAGE_PROCESSING_PROFILE_CHANGED");
                var occupied = (await s.Rows<CountRow>("ra_ocr_job", new() { ["profile_config_id"] = profile.Id }, limit: 1,
                    condition: "AND status IN ('queued','processing','retry_pending')", select: "COUNT(*) AS Value")).Single().Value;
                if (occupied >= engine.MaxParallelJobs) throw new StorageProcessingException("STORAGE_PROCESSING_PROVIDER_BUSY");
            }
            if (office is not null) {
                if (office.ProfileConfigId is null) throw new StorageProcessingException("STORAGE_PROCESSING_PROFILE_INVALID");
                var officeProfile = (await s.Rows<OfficeProfileConfig>("ra_office_profile_config", new() { ["id"] = office.ProfileConfigId.Value }, true, 1)).SingleOrDefault()
                    ?? throw new StorageProcessingException("STORAGE_PROCESSING_PROFILE_INVALID");
                var officeEngine = (await s.Rows<OfficeEngineConfig>("ra_office_engine_config", new() { ["id"] = officeProfile.EngineConfigId }, true, 1)).SingleOrDefault()
                    ?? throw new StorageProcessingException("STORAGE_PROCESSING_PROFILE_INVALID");
                if (!officeProfile.IsActive || !officeEngine.IsActive || officeEngine.MaxParallelJobs < 1)
                    throw new StorageProcessingException("STORAGE_PROCESSING_POLICY_CHANGED");
                var occupied = (await s.Rows<CountRow>("ra_office_job", new() { ["profile_config_id"] = officeProfile.Id }, limit: 1,
                    condition: "AND status IN ('queued','processing','retry_pending')", select: "COUNT(*) AS Value")).Single().Value;
                if (occupied >= officeEngine.MaxParallelJobs) throw new StorageProcessingException("STORAGE_PROCESSING_PROVIDER_BUSY");
            }
            long? ocrId = ocr is null ? null : await s.Insert("ra_ocr_job", ocr);
            long? officeId = office is null ? null : await s.Insert("ra_office_job", office);
            parent.ProcessorJobId = ocrId ?? officeId;
            var parentId = await s.Insert("ra_docproc_job", parent);
            var dispatch = new StorageProcessingDispatch {
                IntentId = row.Id, ManifestFileId = file.Id, DispatchKey = key.Digest, CanonicalIdentity = key.CanonicalBase64,
                ProcessorType = parent.ProcessorType.ToLowerInvariant(), DocprocJobId = parentId, OcrJobId = ocrId, OfficeJobId = officeId,
                Status = parent.ProcessorType == "UNSUPPORTED" ? "unsupported" : "queued", CreatedAt = DateTime.UtcNow
            };
            dispatch.Id = await s.Insert("dispatch", dispatch);
            if (row.Status != "dispatched") {
                StorageProcessingIntentStateMachine.Validate(row.Status, "dispatched", new(true, true, true, true));
                await s.Update("intent", IdentityFilter(claim.Identity, row.Id), new() { ["status"] = "dispatched", ["updated_at"] = DateTime.UtcNow });
            }
            return dispatch;
        }, token);
}
