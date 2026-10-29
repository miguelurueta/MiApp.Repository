using MiApp.Models.Models.DocumentProcessing.IntegracionAlmacenamientoContextoSolicitud;
using MiApp.Models.Models.DocumentProcessing.Office;

namespace MiApp.Repository.Repositorio.DocumentProcessing.IntegracionAlmacenamientoContextoSolicitud;

public interface IStorageProcessingResultRepository
{
    Task<IReadOnlyList<OfficeTextChunk>> OfficePageAsync(StorageProcessingIdentity identity, long intentId, long fileId,
        int page, int pageSize, CancellationToken token = default);
}

public sealed class StorageProcessingResultRepository(StorageProcessingStore store) : IStorageProcessingResultRepository
{
    public Task<IReadOnlyList<OfficeTextChunk>> OfficePageAsync(StorageProcessingIdentity identity, long intentId, long fileId,
        int page, int pageSize, CancellationToken token = default)
    {
        if (page is < 1 or > 10000 || pageSize is < 1 or > 200) throw new StorageProcessingException("STORAGE_PROCESSING_PAGE_INVALID");
        return store.Transaction<IReadOnlyList<OfficeTextChunk>>(identity.Scope, async s => {
            var intent = (await s.Rows<StorageProcessingIntent>("intent", new() { ["id"] = intentId, ["cabinet"] = identity.Cabinet, ["document_id"] = identity.DocumentId }, limit: 1)).SingleOrDefault()
                ?? throw new StorageProcessingException("STORAGE_PROCESSING_INTENT_NOT_FOUND");
            if (intent.ManifestId is null) throw new StorageProcessingException("STORAGE_PROCESSING_MANIFEST_REQUIRED");
            var file = await s.Rows<StorageProcessingManifestFile>("manifest_file", new() { ["id"] = fileId, ["manifest_id"] = intent.ManifestId.Value }, limit: 1);
            if (file.Length != 1) throw new StorageProcessingException("STORAGE_PROCESSING_FILE_NOT_FOUND");
            var dispatch = (await s.Rows<StorageProcessingDispatch>("dispatch", new() { ["intent_id"] = intentId, ["manifest_file_id"] = fileId }, limit: 1)).SingleOrDefault();
            if (dispatch?.OfficeJobId is null) throw new StorageProcessingException("STORAGE_PROCESSING_DISPATCH_JOB_MISSING");
            // SheetName is not assumed: deployed MySQL 5.1 schemas can lack it.
            return await s.Rows<OfficeTextChunk>("ra_office_text_chunk", new() { ["office_job_id"] = dispatch.OfficeJobId.Value },
                limit: pageSize, offset: checked((page - 1) * pageSize),
                select: "id AS Id,office_job_id AS OfficeJobId,artifact_id AS ArtifactId,chunk_index AS ChunkIndex,chunk_text AS ChunkText,chunk_hash AS ChunkHash,page_number AS PageNumber");
        }, token);
    }
}
