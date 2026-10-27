using MiApp.Models.Models.DocumentProcessing.IntegracionAlmacenamientoContextoSolicitud;
namespace MiApp.Repository.Repositorio.DocumentProcessing.IntegracionAlmacenamientoContextoSolicitud;

public interface IStorageProcessingIntentRepository
{
    Task<StorageProcessingIntent> RegisterAsync(StorageProcessingIdentity identity, string storageOperationId, string operation, string profileKey, string profileVersion, string extractorVersion, string policySnapshot, string requestId, CancellationToken token = default);
    Task<StorageProcessingIntent?> GetAsync(StorageProcessingIdentity identity, long id, CancellationToken token = default);
    Task<IReadOnlyList<StorageProcessingIntent>> ListAsync(StorageProcessingIdentity identity, CancellationToken token = default);
    Task<StorageProcessingIntent> MaterializeAsync(StorageProcessingIdentity identity, long id, long expectedRevision, long manifestId, StorageProcessingEffectivePolicy policy, CancellationToken token = default);
    Task<bool> TransitionAsync(StorageProcessingIdentity identity, long id, long expectedRevision, string from, string to, StorageProcessingTransitionContext context, string? leaseOwner = null, DateTime? leaseUntil = null, DateTime? nextAttemptAt = null, CancellationToken token = default);
}
public sealed class StorageProcessingIntentRepository(StorageProcessingStore store) : IStorageProcessingIntentRepository
{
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
