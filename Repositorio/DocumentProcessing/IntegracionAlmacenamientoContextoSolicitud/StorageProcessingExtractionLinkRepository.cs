using MiApp.Models.Models.DocumentProcessing.IntegracionAlmacenamientoContextoSolicitud;
using Microsoft.Extensions.Configuration;
namespace MiApp.Repository.Repositorio.DocumentProcessing.IntegracionAlmacenamientoContextoSolicitud;

public interface IStorageProcessingExtractionLinkRepository
{
    Task<StorageProcessingExtractionLink> LinkClaimAsync(StorageProcessingClaim claim, long manifestFileId, long jobId, long? artifactId, CancellationToken token = default)
        => throw new NotSupportedException("STORAGE_PROCESSING_FENCED_LINK_REQUIRED");
    Task<StorageProcessingExtractionLink> LinkAsync(StorageProcessingIdentity identity, long intentId, long manifestFileId, long jobId, long? artifactId, CancellationToken token = default);
    Task<StorageProcessingRetentionReference> RetainAsync(StorageProcessingIdentity identity, long linkId, string consumer, string externalReference, CancellationToken token = default);
    Task<bool> ReleaseAsync(StorageProcessingIdentity identity, long referenceId, int actorId, string requestId, CancellationToken token = default);
}
public sealed class StorageProcessingExtractionLinkRepository(StorageProcessingStore store, IConfiguration configuration) : IStorageProcessingExtractionLinkRepository
{
    private sealed class Job { public long Id { get; set; } public string? StoredAlias { get; set; } public string? StoredGabinete { get; set; } public long? StoredIdDocumento { get; set; } }
    private sealed class Artifact { public long Id { get; set; } public long DocprocJobId { get; set; } }
    private static async Task<StorageProcessingIntent> RequireIntent(StorageProcessingStore.Session s, StorageProcessingIdentity identity, long id) =>
        (await s.Rows<StorageProcessingIntent>("intent", new() { ["id"] = id, ["cabinet"] = identity.Cabinet, ["document_id"] = identity.DocumentId }, true)).SingleOrDefault()
        ?? throw new StorageProcessingException("STORAGE_PROCESSING_INTENT_NOT_FOUND");
    private static async Task<StorageProcessingExtractionLink> RequireLink(StorageProcessingStore.Session s, StorageProcessingIdentity identity, long id)
    {
        var row = (await s.Rows<StorageProcessingExtractionLink>("extraction_link", new() { ["id"] = id }, true)).SingleOrDefault()
            ?? throw new StorageProcessingException("STORAGE_PROCESSING_LINK_NOT_FOUND");
        await RequireIntent(s, identity, row.IntentId); return row;
    }
    public Task<StorageProcessingExtractionLink> LinkAsync(StorageProcessingIdentity identity, long intentId, long manifestFileId, long jobId, long? artifactId, CancellationToken token = default)
        => LinkCore(identity, intentId, manifestFileId, jobId, artifactId, null, token);

    public Task<StorageProcessingExtractionLink> LinkClaimAsync(StorageProcessingClaim claim, long manifestFileId, long jobId, long? artifactId, CancellationToken token = default)
        => LinkCore(claim.Identity, claim.Intent.Id, manifestFileId, jobId, artifactId, claim, token);

    private async Task<StorageProcessingExtractionLink> LinkCore(StorageProcessingIdentity identity, long intentId, long manifestFileId, long jobId, long? artifactId, StorageProcessingClaim? claim, CancellationToken token)
    {
        StorageProcessingCanonicalKey? requested = null;
        try {
            return await store.Transaction(identity.Scope, async s => {
                var intent = await RequireIntent(s, identity, intentId);
                var now = claim is null ? DateTime.UtcNow : await s.UtcNowAsync();
                if (claim is not null && (intent.Revision != claim.Revision || intent.LeaseOwner != claim.Owner
                    || intent.LeaseUntil is null || intent.LeaseUntil <= now || intent.Status != "dispatched"))
                    throw new StorageProcessingException("STORAGE_PROCESSING_LEASE_LOST");
                if (intent.ManifestId is null || intent.CanonicalIdentity is null) throw new StorageProcessingException("STORAGE_PROCESSING_MANIFEST_REQUIRED");
                var file = (await s.Rows<StorageProcessingManifestFile>("manifest_file", new() { ["id"] = manifestFileId, ["manifest_id"] = intent.ManifestId.Value }, true)).SingleOrDefault()
                    ?? throw new StorageProcessingException("STORAGE_PROCESSING_FILE_NOT_FOUND");
                var job = await s.Existing<Job>("ra_docproc_job", "id AS Id,stored_alias AS StoredAlias,stored_gabinete AS StoredGabinete,stored_id_documento AS StoredIdDocumento", jobId);
                var recordedScope = string.IsNullOrWhiteSpace(job?.StoredAlias) ? identity.Scope.ScopeKey
                    : configuration.GetSection("DocumentProcessing:StorageIntegration:BaseScopes").GetChildren()
                        .SingleOrDefault(x => string.Equals(x.Key, job.StoredAlias, StringComparison.OrdinalIgnoreCase))?.Value;
                if (job is null || job.StoredGabinete != identity.Cabinet || job.StoredIdDocumento != identity.DocumentId
                    || !string.Equals(recordedScope, identity.Scope.ScopeKey, StringComparison.Ordinal))
                    throw new StorageProcessingException("STORAGE_PROCESSING_JOB_IDENTITY_MISMATCH");
                if (artifactId.HasValue) {
                    var artifact = await s.Existing<Artifact>("ra_docproc_artifact", "id AS Id,docproc_job_id AS DocprocJobId", artifactId.Value);
                    if (artifact?.DocprocJobId != jobId) throw new StorageProcessingException("STORAGE_PROCESSING_ARTIFACT_MISMATCH");
                }
                requested = StorageProcessingCanonicalIdentity.Encode("storage-extraction-link-v1", intent.CanonicalIdentity,
                    file.LogicalFileId, StorageProcessingCanonicalIdentity.Number(jobId),
                    artifactId.HasValue ? StorageProcessingCanonicalIdentity.Number(artifactId.Value) : null);
                var row = new StorageProcessingExtractionLink {
                    IntentId = intentId, ManifestFileId = manifestFileId, DocprocJobId = jobId, DocprocArtifactId = artifactId,
                    LinkKey = requested.Digest, CanonicalIdentity = requested.CanonicalBase64, CreatedAt = DateTime.UtcNow
                };
                row.Id = await s.Insert("extraction_link", row); return row;
            }, token);
        }
        catch (Exception ex) when (requested is not null && StorageProcessingStore.IsDuplicate(ex)) {
            return await store.Transaction(identity.Scope, async s => {
                var row = (await s.Rows<StorageProcessingExtractionLink>("extraction_link", new() { ["link_key"] = requested.Digest })).SingleOrDefault()
                    ?? throw new StorageProcessingException("STORAGE_PROCESSING_IDENTITY_CONFLICT");
                await RequireIntent(s, identity, row.IntentId);
                StorageProcessingCanonicalIdentity.RequireEquivalent(requested, new(row.LinkKey, row.CanonicalIdentity)); return row;
            }, token);
        }
    }
    public async Task<StorageProcessingRetentionReference> RetainAsync(StorageProcessingIdentity identity, long linkId, string consumer, string externalReference, CancellationToken token = default)
    {
        StorageProcessingCanonicalIdentity.Required(consumer, 80);
        StorageProcessingCanonicalIdentity.Required(externalReference, 200);
        var requested = StorageProcessingCanonicalIdentity.Encode("storage-retention-reference-v1", StorageProcessingCanonicalIdentity.Number(linkId), consumer, externalReference);
        try {
            return await store.Transaction(identity.Scope, async s => {
                await RequireLink(s, identity, linkId);
                var row = new StorageProcessingRetentionReference { ExtractionLinkId = linkId, Consumer = consumer, ExternalReference = externalReference, ReferenceKey = requested.Digest, CreatedAt = DateTime.UtcNow };
                row.Id = await s.Insert("retention_reference", row); return row;
            }, token);
        }
        catch (Exception ex) when (StorageProcessingStore.IsDuplicate(ex)) {
            return await store.Transaction(identity.Scope, async s => {
                var row = (await s.Rows<StorageProcessingRetentionReference>("retention_reference", new() { ["reference_key"] = requested.Digest })).SingleOrDefault()
                    ?? throw new StorageProcessingException("STORAGE_PROCESSING_IDENTITY_CONFLICT");
                await RequireLink(s, identity, row.ExtractionLinkId);
                if (row.Consumer != consumer || row.ExternalReference != externalReference || row.ExtractionLinkId != linkId)
                    throw new StorageProcessingException("STORAGE_PROCESSING_IDENTITY_CONFLICT");
                if (row.ReleasedAt.HasValue) throw new StorageProcessingException("STORAGE_PROCESSING_REFERENCE_RELEASED");
                return row;
            }, token);
        }
    }
    public Task<bool> ReleaseAsync(StorageProcessingIdentity identity, long referenceId, int actorId, string requestId, CancellationToken token = default)
    {
        if (actorId <= 0) throw new StorageProcessingException("STORAGE_PROCESSING_ACTOR_INVALID");
        StorageProcessingCanonicalIdentity.Required(requestId, 120);
        return store.Transaction(identity.Scope, async s => {
            var row = (await s.Rows<StorageProcessingRetentionReference>("retention_reference", new() { ["id"] = referenceId }, true)).SingleOrDefault()
                ?? throw new StorageProcessingException("STORAGE_PROCESSING_REFERENCE_NOT_FOUND");
            await RequireLink(s, identity, row.ExtractionLinkId);
            if (row.ReleasedAt.HasValue) return false;
            return await s.Update("retention_reference", new() { ["id"] = referenceId }, new() { ["released_at"] = DateTime.UtcNow, ["released_by"] = actorId, ["release_request_id"] = requestId }, scoped: false);
        }, token);
    }
}
