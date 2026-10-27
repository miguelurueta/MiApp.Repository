using System.Text.Json;
using MiApp.Models.Models.DocumentProcessing.IntegracionAlmacenamientoContextoSolicitud;
namespace MiApp.Repository.Repositorio.DocumentProcessing.IntegracionAlmacenamientoContextoSolicitud;

public interface IStorageProcessingPolicyRepository
{
    Task<StorageProcessingPolicy?> GetAsync(StorageProcessingScope scope, string cabinet, CancellationToken token = default);
    Task<StorageProcessingPolicy> SaveAsync(StorageProcessingScope scope, StorageProcessingPolicy desired, long expectedRevision, int actorId, string requestId, CancellationToken token = default);
}
public sealed class StorageProcessingPolicyRepository(StorageProcessingStore store) : IStorageProcessingPolicyRepository
{
    public Task<StorageProcessingPolicy?> GetAsync(StorageProcessingScope scope, string cabinet, CancellationToken token = default) =>
        store.Transaction(scope, async s => (await s.Rows<StorageProcessingPolicy>("policy", new() { ["cabinet"] = cabinet })).SingleOrDefault(), token);
    public Task<StorageProcessingPolicy> SaveAsync(StorageProcessingScope scope, StorageProcessingPolicy desired, long expectedRevision, int actorId, string requestId, CancellationToken token = default)
    {
        if (actorId <= 0 || expectedRevision < 0 || desired.ScopeKey != scope.ScopeKey
            || desired.Mode is not ("enabled" or "disabled" or "inherit") || desired.Cabinet == "" && desired.Mode == "inherit"
            || desired.MaxBytes == 0 || desired.MaxPages <= 0)
            throw new StorageProcessingException("STORAGE_PROCESSING_POLICY_INVALID");
        StorageProcessingCanonicalIdentity.Required(requestId, 120);
        if (desired.ProfileKey is not null) StorageProcessingCanonicalIdentity.Required(desired.ProfileKey, 80);
        var key = StorageProcessingCanonicalIdentity.Policy(scope, desired.Cabinet);
        return store.Transaction(scope, async s => {
            var current = (await s.Rows<StorageProcessingPolicy>("policy", new() { ["policy_key"] = key.Digest }, true)).SingleOrDefault();
            if (current is not null && current.Cabinet != desired.Cabinet) throw new StorageProcessingException("STORAGE_PROCESSING_IDENTITY_CONFLICT");
            if ((current?.Revision ?? 0) != expectedRevision) throw new StorageProcessingException("STORAGE_PROCESSING_REVISION_CONFLICT");
            // New object: do not mutate the caller's policy across a failed transaction.
            var result = new StorageProcessingPolicy {
                ScopeKey = scope.ScopeKey, Cabinet = desired.Cabinet, PolicyKey = key.Digest, Mode = desired.Mode,
                ProfileKey = desired.ProfileKey, MaxBytes = desired.MaxBytes, MaxPages = desired.MaxPages, Paused = desired.Paused,
                Revision = checked(expectedRevision + 1), UpdatedBy = actorId, RequestId = requestId,
                CreatedAt = current?.CreatedAt ?? DateTime.UtcNow, UpdatedAt = DateTime.UtcNow
            };
            if (current is null) result.Id = await s.Insert("policy", result);
            else {
                result.Id = current.Id;
                if (!await s.Update("policy", new() { ["id"] = result.Id, ["revision"] = expectedRevision }, new() {
                    ["mode"] = result.Mode, ["profile_key"] = result.ProfileKey, ["max_bytes"] = result.MaxBytes,
                    ["max_pages"] = result.MaxPages, ["paused"] = result.Paused, ["revision"] = result.Revision,
                    ["updated_by"] = actorId, ["request_id"] = requestId, ["updated_at"] = result.UpdatedAt
                })) throw new StorageProcessingException("STORAGE_PROCESSING_REVISION_CONFLICT");
            }
            await s.Insert("policy_audit", new StorageProcessingPolicyAudit {
                PolicyId = result.Id, Revision = result.Revision, ActorId = actorId, RequestId = requestId,
                Snapshot = JsonSerializer.Serialize(new { Before = current, After = result }), CreatedAt = DateTime.UtcNow
            });
            return result;
        }, token);
    }
}
