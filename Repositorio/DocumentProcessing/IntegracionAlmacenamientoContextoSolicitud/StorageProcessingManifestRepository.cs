using MiApp.Models.Models.DocumentProcessing.IntegracionAlmacenamientoContextoSolicitud;
namespace MiApp.Repository.Repositorio.DocumentProcessing.IntegracionAlmacenamientoContextoSolicitud;

public interface IStorageProcessingManifestRepository
{
    Task<StorageProcessingManifest> RegisterAsync(StorageProcessingIdentity identity, StorageProcessingManifestDescriptor manifest, string confirmationToken, CancellationToken token = default);
}
public sealed class StorageProcessingManifestRepository(StorageProcessingStore store) : IStorageProcessingManifestRepository
{
    public async Task<StorageProcessingManifest> RegisterAsync(StorageProcessingIdentity identity, StorageProcessingManifestDescriptor manifest, string confirmationToken, CancellationToken token = default)
    {
        var actual = StorageProcessingManifestVersion.Compute(manifest.Files);
        StorageProcessingCanonicalIdentity.RequireEquivalent(manifest.Content, actual.Content);
        StorageProcessingCanonicalIdentity.Required(confirmationToken, 120);
        var key = StorageProcessingCanonicalIdentity.Manifest(identity, actual.Content.Digest);
        try {
            return await store.Transaction(identity.Scope, async s => {
                var row = new StorageProcessingManifest {
                    ScopeKey = identity.Scope.ScopeKey, Cabinet = identity.Cabinet, DocumentId = identity.DocumentId,
                    ManifestKey = key.Digest, ContentVersion = actual.Content.Digest, CanonicalManifest = actual.Content.CanonicalBase64,
                    ConfirmationToken = confirmationToken, CreatedAt = DateTime.UtcNow
                };
                row.Id = await s.Insert("manifest", row);
                foreach (var file in actual.Files) await s.Insert("manifest_file", new StorageProcessingManifestFile {
                    ManifestId = row.Id, Ordinal = file.Ordinal, LogicalFileId = file.LogicalFileId,
                    FileHash = file.FileHash, SizeBytes = file.SizeBytes, CreatedAt = row.CreatedAt
                });
                return row;
            }, token);
        }
        catch (Exception ex) when (StorageProcessingStore.IsDuplicate(ex)) {
            return await store.Transaction(identity.Scope, async s => {
                var row = (await s.Rows<StorageProcessingManifest>("manifest", new() {
                    ["manifest_key"] = key.Digest, ["cabinet"] = identity.Cabinet, ["document_id"] = identity.DocumentId
                })).SingleOrDefault() ?? throw new StorageProcessingException("STORAGE_PROCESSING_IDENTITY_CONFLICT");
                if (row.CanonicalManifest != actual.Content.CanonicalBase64) throw new StorageProcessingException("STORAGE_PROCESSING_IDENTITY_CONFLICT");
                return row;
            }, token);
        }
    }
}
