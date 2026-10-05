using MiApp.Models.Models.GestorDocumental.Editor;
using MiApp.Repository.DataAccess;

namespace MiApp.Repository.Repositorio.GestorDocumental.Editor;

public enum EditorImageContentRepositoryStatus
{
    Success,
    NotFound,
    Duplicate,
    InfrastructureError
}

public sealed record EditorImageContentRepositoryResult(
    EditorImageContentRepositoryStatus Status,
    RaEditorDocumentImage? Image = null,
    string? TechnicalDetail = null);

public interface ISolicitaEditorImageContentRepository
{
    Task<EditorImageContentRepositoryResult> GetActiveByUidAsync(
        string imageUid,
        string defaultDbAlias,
        CancellationToken cancellationToken = default);
}

/// <summary>Reads an active editor image from the authenticated company database.</summary>
public sealed class SolicitaEditorImageContentRepository : ISolicitaEditorImageContentRepository
{
    private readonly IDapperCrudEngine _dapperCrudEngine;

    public SolicitaEditorImageContentRepository(IDapperCrudEngine dapperCrudEngine)
    {
        _dapperCrudEngine = dapperCrudEngine;
    }

    /// <summary>
    /// Retrieves at most two active rows so a duplicated ImageUid is never hidden.
    /// </summary>
    public async Task<EditorImageContentRepositoryResult> GetActiveByUidAsync(
        string imageUid,
        string defaultDbAlias,
        CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();

        try
        {
            var options = new QueryOptions
            {
                TableName = "ra_editor_document_images",
                DefaultAlias = defaultDbAlias,
                MapColumnAttributes = true,
                Columns =
                [
                    "ImageUid",
                    "ContentType",
                    "FileSize",
                    "StorageTypeCode",
                    "ImageBytes",
                    "DeletedAt"
                ],
                Filters = new Dictionary<string, object>
                {
                    ["ImageUid"] = imageUid
                },
                NullFilters = ["DeletedAt"],
                Limit = 2
            };

            var queryResult = await _dapperCrudEngine
                .GetAllAsync<RaEditorDocumentImage>(options)
                .ConfigureAwait(false);

            cancellationToken.ThrowIfCancellationRequested();

            if (queryResult is null || !queryResult.Success)
            {
                return new(
                    EditorImageContentRepositoryStatus.InfrastructureError,
                    TechnicalDetail: queryResult?.ErrorMessage ?? queryResult?.Message ?? "No database response");
            }

            var rows = queryResult.Data?.Take(2).ToArray() ?? [];
            return rows.Length switch
            {
                0 => new(EditorImageContentRepositoryStatus.NotFound),
                1 => new(EditorImageContentRepositoryStatus.Success, rows[0]),
                _ => new(EditorImageContentRepositoryStatus.Duplicate)
            };
        }
        catch (OperationCanceledException)
        {
            throw;
        }
        catch (Exception ex)
        {
            return new(EditorImageContentRepositoryStatus.InfrastructureError, TechnicalDetail: ex.Message);
        }
    }
}

