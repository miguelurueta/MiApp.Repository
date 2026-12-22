using System.Data;
using System.Text.Json;
using MiApp.Models.Models.DocumentProcessing.IntegracionAlmacenamientoContextoSolicitud;
namespace MiApp.Repository.Repositorio.DocumentProcessing.IntegracionAlmacenamientoContextoSolicitud;

public interface IStorageProcessingIntentRepository
{
    Task<bool> IsJobLinkedAsync(StorageProcessingIdentity identity, long intentId, long jobId, CancellationToken token = default);
    Task<StorageProcessingIntent?> LatestAsync(StorageProcessingIdentity identity, CancellationToken token = default);
    Task<StorageProcessingIntent> RegisterEnlistedAsync(StorageProcessingAdmission admission, string requestId, IDbConnection connection, IDbTransaction transaction, CancellationToken token = default);
    Task<IReadOnlyList<StorageProcessingIntent>> PendingPageAsync(StorageProcessingScope scope, long afterId, int limit, CancellationToken token = default);
    Task<bool> DocumentExistsAsync(StorageProcessingIdentity identity, CancellationToken token = default);
    Task<bool> CancelAtomicAsync(StorageProcessingIdentity identity, long id, CancellationToken token = default);
    Task<bool> CancelPendingAsync(StorageProcessingIdentity identity, long id, long revision, CancellationToken token = default);
    Task<StorageProcessingIntent> RegisterAsync(StorageProcessingIdentity identity, string storageOperationId, string operation, string profileKey, string profileVersion, string extractorVersion, string policySnapshot, string requestId, CancellationToken token = default);
    Task<StorageProcessingIntent?> GetAsync(StorageProcessingIdentity identity, long id, CancellationToken token = default);
    Task<IReadOnlyList<StorageProcessingIntent>> ListAsync(StorageProcessingIdentity identity, CancellationToken token = default);
    Task<StorageProcessingIntent> MaterializeAsync(StorageProcessingIdentity identity, long id, long expectedRevision, long manifestId, StorageProcessingEffectivePolicy policy, CancellationToken token = default);
    Task<bool> TransitionAsync(StorageProcessingIdentity identity, long id, long expectedRevision, string from, string to, StorageProcessingTransitionContext context, string? leaseOwner = null, DateTime? leaseUntil = null, DateTime? nextAttemptAt = null, CancellationToken token = default);
}
public sealed class StorageProcessingIntentRepository(StorageProcessingStore store) : IStorageProcessingIntentRepository
{
    public Task<bool> IsJobLinkedAsync(StorageProcessingIdentity identity, long intentId, long jobId, CancellationToken token = default) =>
        store.Transaction(identity.Scope, async s => {
            var row = (await s.Rows<StorageProcessingIntent>("intent", Filters(identity, intentId))).SingleOrDefault();
            if (row?.ManifestId is null || row.Status is not ("ready" or "paused" or "dispatched" or "completed")
                && !(row.Status == "failed" && row.LastErrorCode == "STORAGE_PROCESSING_PARTIAL")) return false;
            var links = await s.Rows<StorageProcessingExtractionLink>("extraction_link", new() { ["intent_id"] = row.Id, ["docproc_job_id"] = jobId }, limit: 1000);
            foreach (var link in links)
                if ((await s.Rows<StorageProcessingManifestFile>("manifest_file", new() { ["id"] = link.ManifestFileId, ["manifest_id"] = row.ManifestId.Value }, limit: 1)).Length > 0) return true;
            return false;
        }, token);
    public Task<StorageProcessingIntent?> LatestAsync(StorageProcessingIdentity identity, CancellationToken token = default) =>
        store.Transaction(identity.Scope, async s => (await s.Rows<StorageProcessingIntent>("intent", Filters(identity), limit: 1, descending: true)).SingleOrDefault(), token);
    /// <summary>Registra admisiones nuevas con versión de extracción por páginas; conserva el replay de una admisión v1 ya existente.</summary>
    /// <param name="admission">Identidad, operación y snapshot autorizado de almacenamiento.</param>
    /// <param name="requestId">Correlación segura de la admisión.</param>
    /// <param name="connection">Conexión de la transacción propietaria.</param>
    /// <param name="transaction">Transacción existente; no cambia históricos al actualizar la versión del extractor.</param>
    /// <param name="token">Cancelación de las consultas y escritura.</param>
    /// <returns>Admisión previa compatible o nueva intención v2 por páginas.</returns>
    /// <remarks>LEG-07: RegisterEnlistedAsync mantiene la firma de IStorageProcessingIntentRepository y sus consumidores de almacenamiento.</remarks>
    public Task<StorageProcessingIntent> RegisterEnlistedAsync(StorageProcessingAdmission admission, string requestId,
        IDbConnection connection, IDbTransaction transaction, CancellationToken token = default)
    {
        var identity = admission.Identity;
        var policy = admission.Snapshot.Policy;
        if (admission.Snapshot.Version != 2 || !policy.Enabled || policy.ProfileKey is null || policy.ProfileVersion is null)
            throw new StorageProcessingException("STORAGE_PROCESSING_ADMISSION_INVALID");
        StorageProcessingCanonicalIdentity.Required(requestId, 120);
        const string versionExtractor = "storage-files-v2-pages";
        var key = StorageProcessingCanonicalIdentity.Admission(identity, admission.StorageOperationId, "extract", policy.ProfileKey, policy.ProfileVersion, versionExtractor);
        var legacyKey = StorageProcessingCanonicalIdentity.Admission(identity, admission.StorageOperationId, "extract", policy.ProfileKey, policy.ProfileVersion, "storage-files-v1");
        var snapshot = StorageProcessingCanonicalIdentity.CanonicalJson(JsonSerializer.Serialize(admission.Snapshot));
        return store.Enlist(identity.Scope, connection, transaction, async session => {
            var filter = Filters(identity); filter["admission_key"] = key.Digest;
            var existing = (await session.Rows<StorageProcessingIntent>("intent", filter, true)).SingleOrDefault();
            var expectedKey = key;
            if (existing is null) {
                filter["admission_key"] = legacyKey.Digest;
                existing = (await session.Rows<StorageProcessingIntent>("intent", filter, true)).SingleOrDefault();
                if (existing is not null) expectedKey = legacyKey;
            }
            if (existing is not null) {
                StorageProcessingCanonicalIdentity.RequireEquivalent(expectedKey, new(existing.AdmissionKey, existing.AdmissionIdentity));
                if (existing.PolicySnapshot != snapshot) throw new StorageProcessingException("STORAGE_PROCESSING_ADMISSION_CONFLICT");
                return existing;
            }
            var row = new StorageProcessingIntent {
                ScopeKey = identity.Scope.ScopeKey, Cabinet = identity.Cabinet, DocumentId = identity.DocumentId,
                AdmissionKey = key.Digest, AdmissionIdentity = key.CanonicalBase64, Operation = "extract",
                ProfileKey = policy.ProfileKey, ProfileVersion = policy.ProfileVersion, ExtractorVersion = versionExtractor,
                PolicySnapshot = snapshot, RequestId = requestId, Status = "waiting_physical_confirmation", Revision = 1, CreatedAt = DateTime.UtcNow
            };
            row.Id = await session.Insert("intent", row); return row;
        }, token);
    }
    public Task<IReadOnlyList<StorageProcessingIntent>> PendingPageAsync(StorageProcessingScope scope, long afterId, int limit, CancellationToken token = default) =>
        store.Transaction<IReadOnlyList<StorageProcessingIntent>>(scope, async s => await s.Rows<StorageProcessingIntent>("intent",
            new() { ["status"] = "waiting_physical_confirmation" }, limit: limit, afterId: afterId), token);
    public Task<bool> DocumentExistsAsync(StorageProcessingIdentity identity, CancellationToken token = default) =>
        store.Transaction(identity.Scope, s => s.DocumentExists(identity), token);
    public Task<bool> CancelAtomicAsync(StorageProcessingIdentity identity, long id, CancellationToken token = default) =>
        store.Transaction(identity.Scope, async s => {
            var row = (await s.Rows<StorageProcessingIntent>("intent", Filters(identity, id), true)).SingleOrDefault();
            if (row is null || row.Status is "cancelled" or "obsolete") return true;
            if (row.Status is not ("waiting_physical_confirmation" or "ready" or "paused")) return false;
            StorageProcessingIntentStateMachine.Validate(row.Status, "cancelled", new());
            var filters = Filters(identity, id); filters["revision"] = row.Revision; filters["status"] = row.Status;
            return await s.Update("intent", filters, new() { ["status"] = "cancelled", ["revision"] = checked(row.Revision + 1), ["updated_at"] = DateTime.UtcNow });
        }, token);
    public Task<bool> CancelPendingAsync(StorageProcessingIdentity identity, long id, long revision, CancellationToken token = default) =>
        TransitionAsync(identity, id, revision, "waiting_physical_confirmation", "cancelled", new(), token: token);
    private static Dictionary<string, object> Filters(StorageProcessingIdentity identity, long? id = null) {
        var filters = new Dictionary<string, object> { ["cabinet"] = identity.Cabinet, ["document_id"] = identity.DocumentId };
        if (id.HasValue) filters["id"] = id.Value; return filters;
    }
    public Task<StorageProcessingIntent?> GetAsync(StorageProcessingIdentity identity, long id, CancellationToken token = default) =>
        store.Transaction(identity.Scope, async s => (await s.Rows<StorageProcessingIntent>("intent", Filters(identity, id))).SingleOrDefault(), token);
    public Task<IReadOnlyList<StorageProcessingIntent>> ListAsync(StorageProcessingIdentity identity, CancellationToken token = default) =>
        store.Transaction<IReadOnlyList<StorageProcessingIntent>>(identity.Scope, async s => await s.Rows<StorageProcessingIntent>("intent", Filters(identity)), token);
    public async Task<StorageProcessingIntent> RegisterAsync(StorageProcessingIdentity identity, string storageOperationId, string operation, string profileKey, string profileVersion, string extractorVersion, string policySnapshot, string requestId, CancellationToken token = default)
    {
        var key = StorageProcessingCanonicalIdentity.Admission(identity, storageOperationId, operation, profileKey, profileVersion, extractorVersion);
        StorageProcessingCanonicalIdentity.Required(requestId, 120);
        var snapshot = StorageProcessingCanonicalIdentity.CanonicalJson(policySnapshot);
        if (string.IsNullOrWhiteSpace(snapshot)) throw new StorageProcessingException("STORAGE_PROCESSING_SNAPSHOT_INVALID");
        try {
            return await store.Transaction(identity.Scope, async s => {
                var row = new StorageProcessingIntent {
                    ScopeKey = identity.Scope.ScopeKey, Cabinet = identity.Cabinet, DocumentId = identity.DocumentId,
                    AdmissionKey = key.Digest, AdmissionIdentity = key.CanonicalBase64, Operation = operation,
                    ProfileKey = profileKey, ProfileVersion = StorageProcessingCanonicalIdentity.Hash(profileVersion), ExtractorVersion = extractorVersion,
                    PolicySnapshot = snapshot, RequestId = requestId, Status = "waiting_physical_confirmation", Revision = 1, CreatedAt = DateTime.UtcNow
                };
                row.Id = await s.Insert("intent", row); return row;
            }, token);
        }
        catch (Exception ex) when (StorageProcessingStore.IsDuplicate(ex)) {
            return await store.Transaction(identity.Scope, async s => {
                var filters = Filters(identity); filters["admission_key"] = key.Digest;
                var row = (await s.Rows<StorageProcessingIntent>("intent", filters)).SingleOrDefault()
                    ?? throw new StorageProcessingException("STORAGE_PROCESSING_IDENTITY_CONFLICT");
                StorageProcessingCanonicalIdentity.RequireEquivalent(key, new(row.AdmissionKey, row.AdmissionIdentity)); return row;
            }, token);
        }
    }
    public async Task<StorageProcessingIntent> MaterializeAsync(StorageProcessingIdentity identity, long id, long expectedRevision, long manifestId, StorageProcessingEffectivePolicy policy, CancellationToken token = default)
    {
        StorageProcessingCanonicalKey? requestedKey = null;
        try {
            return await store.Transaction(identity.Scope, async s => {
                var row = (await s.Rows<StorageProcessingIntent>("intent", Filters(identity, id), true)).SingleOrDefault()
                    ?? throw new StorageProcessingException("STORAGE_PROCESSING_INTENT_NOT_FOUND");
                if (row.Revision != expectedRevision || row.Status != "waiting_physical_confirmation") throw new StorageProcessingException("STORAGE_PROCESSING_REVISION_CONFLICT");
                var filter = Filters(identity, manifestId);
                var manifest = (await s.Rows<StorageProcessingManifest>("manifest", filter, true)).SingleOrDefault()
                    ?? throw new StorageProcessingException("STORAGE_PROCESSING_MANIFEST_NOT_FOUND");
                if (policy.CanDispatch && (row.ProfileKey != policy.ProfileKey || row.ProfileVersion != policy.ProfileVersion))
                    throw new StorageProcessingException("STORAGE_PROCESSING_PROFILE_CHANGED");
                requestedKey = StorageProcessingCanonicalIdentity.Intent(identity, manifest.ContentVersion, row.Operation, row.ProfileKey, row.ProfileVersion, row.ExtractorVersion);
                var target = policy.CanDispatch ? "ready" : "paused";
                StorageProcessingIntentStateMachine.Validate(row.Status, target, new(true, true, policy.CanDispatch));
                var filters = Filters(identity, id); filters["revision"] = expectedRevision; filters["status"] = row.Status;
                if (!await s.Update("intent", filters, new() {
                    ["manifest_id"] = manifest.Id, ["content_version"] = manifest.ContentVersion,
                    ["dedupe_key"] = requestedKey.Digest, ["canonical_identity"] = requestedKey.CanonicalBase64,
                    ["status"] = target, ["revision"] = checked(expectedRevision + 1), ["updated_at"] = DateTime.UtcNow
                })) throw new StorageProcessingException("STORAGE_PROCESSING_REVISION_CONFLICT");
                return (await s.Rows<StorageProcessingIntent>("intent", Filters(identity, id))).Single();
            }, token);
        }
        catch (Exception ex) when (requestedKey is not null && StorageProcessingStore.IsDuplicate(ex)) {
            return await store.Transaction(identity.Scope, async s => {
                var filters = Filters(identity); filters["dedupe_key"] = requestedKey.Digest;
                var canonical = (await s.Rows<StorageProcessingIntent>("intent", filters, true)).SingleOrDefault()
                    ?? throw new StorageProcessingException("STORAGE_PROCESSING_IDENTITY_CONFLICT");
                StorageProcessingCanonicalIdentity.RequireEquivalent(requestedKey, new(canonical.DedupeKey!, canonical.CanonicalIdentity!));
                var pending = Filters(identity, id); pending["revision"] = expectedRevision; pending["status"] = "waiting_physical_confirmation";
                if (!await s.Update("intent", pending, new() { ["status"] = "obsolete", ["duplicate_of_id"] = canonical.Id, ["revision"] = checked(expectedRevision + 1), ["updated_at"] = DateTime.UtcNow }))
                    throw new StorageProcessingException("STORAGE_PROCESSING_REVISION_CONFLICT");
                return canonical;
            }, token);
        }
    }
    public Task<bool> TransitionAsync(StorageProcessingIdentity identity, long id, long expectedRevision, string from, string to, StorageProcessingTransitionContext context,
        string? leaseOwner = null, DateTime? leaseUntil = null, DateTime? nextAttemptAt = null, CancellationToken token = default)
    {
        StorageProcessingIntentStateMachine.Validate(from, to, context);
        if (to == "dispatched" && (string.IsNullOrWhiteSpace(leaseOwner) || leaseOwner.Length > 120 || leaseUntil <= DateTime.UtcNow || !leaseUntil.HasValue))
            throw new StorageProcessingException("STORAGE_PROCESSING_LEASE_INVALID");
        return store.Transaction(identity.Scope, async s => {
            var row = (await s.Rows<StorageProcessingIntent>("intent", Filters(identity, id), true)).SingleOrDefault();
            if (row is null || row.Revision != expectedRevision || row.Status != from) return false;
            if (to is "ready" or "paused" or "dispatched" && (row.ManifestId is null || row.DedupeKey is null))
                throw new StorageProcessingException("STORAGE_PROCESSING_MANIFEST_REQUIRED");
            var filters = Filters(identity, id); filters["revision"] = expectedRevision; filters["status"] = from;
            return await s.Update("intent", filters, new() {
                ["status"] = to, ["revision"] = checked(expectedRevision + 1), ["updated_at"] = DateTime.UtcNow,
                ["lease_owner"] = to == "dispatched" ? leaseOwner : null, ["lease_until"] = to == "dispatched" ? leaseUntil : null,
                ["attempts"] = to == "dispatched" ? checked(row.Attempts + 1) : row.Attempts, ["next_attempt_at"] = nextAttemptAt
            });
        }, token);
    }
}
