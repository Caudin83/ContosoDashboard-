using ContosoDashboard.Models;

namespace ContosoDashboard.Services;

public sealed record UploadDocumentRequest(
    string Title,
    string? Description,
    string Category,
    int? ProjectId,
    IReadOnlyCollection<string> Tags);

public sealed record DocumentListItem(
    int DocumentId,
    string Title,
    string Category,
    DateTime UploadedAt,
    long FileSize,
    string? ProjectName,
    string OriginalFileName,
    string FileType,
    string Revision);

public sealed record DocumentContent(
    Stream Stream,
    string OriginalFileName,
    string ContentType,
    long FileSize);

public interface IDocumentService
{
    Task<DocumentOperationResult<DocumentListItem>> UploadAsync(
        UploadDocumentRequest request,
        string originalFileName,
        Stream fileStream,
        long declaredSize,
        int requestingUserId,
        CancellationToken cancellationToken = default);

    Task<IReadOnlyList<DocumentListItem>> GetMyDocumentsAsync(
        int requestingUserId,
        CancellationToken cancellationToken = default);

    Task<DocumentOperationResult<DocumentContent>> GetContentAsync(
        int documentId,
        int requestingUserId,
        bool preview = false,
        CancellationToken cancellationToken = default);
}
