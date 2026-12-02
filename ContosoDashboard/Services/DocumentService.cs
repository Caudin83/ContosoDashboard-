using System.Text;
using System.Globalization;
using ContosoDashboard.Data;
using ContosoDashboard.Models;
using Microsoft.EntityFrameworkCore;

namespace ContosoDashboard.Services;

public sealed class DocumentService : IDocumentService
{
    private static readonly HashSet<string> Categories = new(StringComparer.Ordinal)
    {
        "Project Documents",
        "Team Resources",
        "Personal Files",
        "Reports",
        "Presentations",
        "Other"
    };

    private readonly ApplicationDbContext _context;
    private readonly IFileStorageService _fileStorage;
    private readonly IDocumentAuthorizationService _authorization;
    private readonly DocumentFileValidator _validator;
    private readonly ISimulatedMalwareScanner _scanner;
    private readonly ILogger<DocumentService> _logger;

    public DocumentService(
        ApplicationDbContext context,
        IFileStorageService fileStorage,
        IDocumentAuthorizationService authorization,
        DocumentFileValidator validator,
        ISimulatedMalwareScanner scanner,
        ILogger<DocumentService> logger)
    {
        _context = context;
        _fileStorage = fileStorage;
        _authorization = authorization;
        _validator = validator;
        _scanner = scanner;
        _logger = logger;
    }

    public async Task<DocumentOperationResult<DocumentListItem>> UploadAsync(
        UploadDocumentRequest request,
        string originalFileName,
        Stream fileStream,
        long declaredSize,
        int requestingUserId,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(request);
        ArgumentNullException.ThrowIfNull(fileStream);

        var metadataError = ValidateMetadata(request);
        if (metadataError is not null)
        {
            return DocumentOperationResult<DocumentListItem>.Failure(
                DocumentOperationStatus.ValidationError,
                metadataError);
        }

        if (declaredSize < 0 || declaredSize > DocumentFileValidator.MaximumFileSizeBytes)
        {
            return DocumentOperationResult<DocumentListItem>.Failure(
                DocumentOperationStatus.ValidationError,
                $"Files must be no larger than {DocumentFileValidator.MaximumFileSizeBytes.ToString("N0", CultureInfo.InvariantCulture)} bytes (25 MB).");
        }

        if (request.ProjectId.HasValue
            && !await _authorization.CanUploadToProjectAsync(
                request.ProjectId.Value,
                requestingUserId,
                cancellationToken))
        {
            return DocumentOperationResult<DocumentListItem>.Failure(
                DocumentOperationStatus.Forbidden,
                "You are not allowed to upload documents to this project.");
        }

        var projectName = request.ProjectId.HasValue
            ? await _context.Projects
                .AsNoTracking()
                .Where(project => project.ProjectId == request.ProjectId.Value)
                .Select(project => project.Name)
                .SingleOrDefaultAsync(cancellationToken)
            : null;

        byte[] content;
        try
        {
            content = await ReadBoundedAsync(fileStream, cancellationToken);
        }
        catch (OperationCanceledException)
        {
            throw;
        }
        catch (DocumentTooLargeException)
        {
            return DocumentOperationResult<DocumentListItem>.Failure(
                DocumentOperationStatus.ValidationError,
                $"Files must be no larger than {DocumentFileValidator.MaximumFileSizeBytes.ToString("N0", CultureInfo.InvariantCulture)} bytes (25 MB).");
        }
        catch (IOException exception)
        {
            _logger.LogWarning(exception, "Reading an uploaded document failed for user {UserId}.", requestingUserId);
            return DocumentOperationResult<DocumentListItem>.Failure(
                DocumentOperationStatus.Failure,
                "The selected file could not be read. Select it again and retry.");
        }

        var validation = _validator.Validate(originalFileName, content);
        if (!validation.IsValid)
        {
            return DocumentOperationResult<DocumentListItem>.Failure(
                DocumentOperationStatus.ValidationError,
                validation.ErrorMessage!);
        }

        var scanResult = _scanner.Scan(content);
        if (!scanResult.Passed)
        {
            return DocumentOperationResult<DocumentListItem>.Failure(
                DocumentOperationStatus.ValidationError,
                scanResult.Message ?? "The simulated training malware check rejected this file.");
        }

        string? storedPath = null;
        Document? document = null;
        try
        {
            await using var contentStream = new MemoryStream(content, writable: false);
            storedPath = await _fileStorage.UploadAsync(
                contentStream,
                requestingUserId,
                request.ProjectId,
                validation.Extension!,
                cancellationToken);

            var now = DateTime.UtcNow;
            document = new Document
            {
                Title = request.Title.Trim(),
                Description = string.IsNullOrWhiteSpace(request.Description) ? null : request.Description.Trim(),
                Category = request.Category,
                OriginalFileName = Path.GetFileName(originalFileName),
                FilePath = storedPath,
                FileType = validation.ContentType!,
                FileSize = content.LongLength,
                UploadedByUserId = requestingUserId,
                UploadedAt = now,
                ModifiedAt = now,
                ProjectId = request.ProjectId,
                Status = DocumentStatus.Active,
                Tags = request.Tags
                    .Select(tag => tag.Trim())
                    .Where(tag => tag.Length > 0)
                    .Distinct(StringComparer.OrdinalIgnoreCase)
                    .Select(tag => new DocumentTag
                    {
                        Value = tag,
                        NormalizedValue = NormalizeTag(tag)
                    })
                    .ToList()
            };
            _context.Documents.Add(document);
            await _context.SaveChangesAsync(cancellationToken);

            return DocumentOperationResult<DocumentListItem>.Success(ToListItem(document, projectName));
        }
        catch (OperationCanceledException)
        {
            await CleanupIncompleteUploadAsync(document, storedPath);
            throw;
        }
        catch (Exception exception) when (exception is DbUpdateException
            or IOException
            or UnauthorizedAccessException
            or AggregateException)
        {
            _logger.LogError(
                exception,
                "Document upload failed for user {UserId}; document metadata was not committed.",
                requestingUserId);
            if (document is not null)
            {
                _context.Entry(document).State = EntityState.Detached;
            }
            var cleanupFailed = await CleanupIncompleteUploadAsync(document: null, storedPath);
            return DocumentOperationResult<DocumentListItem>.Failure(
                DocumentOperationStatus.Failure,
                cleanupFailed
                    ? "The upload failed and its incomplete file could not be removed. Contact an administrator."
                    : "The upload could not be saved. No document was created; retry the upload.");
        }
    }

    public async Task<IReadOnlyList<DocumentListItem>> GetMyDocumentsAsync(
        int requestingUserId,
        CancellationToken cancellationToken = default)
    {
        return await _context.Documents
            .AsNoTracking()
            .Where(document => document.UploadedByUserId == requestingUserId
                && document.Status == DocumentStatus.Active)
            .OrderByDescending(document => document.UploadedAt)
            .Select(document => new DocumentListItem(
                document.DocumentId,
                document.Title,
                document.Category,
                document.UploadedAt,
                document.FileSize,
                document.Project == null ? null : document.Project.Name,
                document.OriginalFileName,
                document.FileType,
                Convert.ToBase64String(document.Revision)))
            .ToListAsync(cancellationToken);
    }

    public async Task<DocumentOperationResult<DocumentContent>> GetContentAsync(
        int documentId,
        int requestingUserId,
        bool preview = false,
        CancellationToken cancellationToken = default)
    {
        if (!await _authorization.CanReadAsync(documentId, requestingUserId, cancellationToken))
        {
            return DocumentOperationResult<DocumentContent>.Failure(
                DocumentOperationStatus.NotFound,
                "The requested document is unavailable.");
        }

        var document = await _context.Documents
            .AsNoTracking()
            .Where(candidate => candidate.DocumentId == documentId
                && candidate.Status == DocumentStatus.Active)
            .Select(candidate => new
            {
                candidate.FilePath,
                candidate.OriginalFileName,
                candidate.FileType,
                candidate.FileSize
            })
            .SingleOrDefaultAsync(cancellationToken);
        if (document is null)
        {
            return DocumentOperationResult<DocumentContent>.Failure(
                DocumentOperationStatus.NotFound,
                "The requested document is unavailable.");
        }

        if (preview && document.FileType is not "application/pdf" and not "image/jpeg" and not "image/png")
        {
            return DocumentOperationResult<DocumentContent>.Failure(
                DocumentOperationStatus.ValidationError,
                "Preview is not available for this file type. Download the document instead.");
        }

        try
        {
            var stream = await _fileStorage.DownloadAsync(document.FilePath, cancellationToken);
            return DocumentOperationResult<DocumentContent>.Success(
                new DocumentContent(
                    stream,
                    document.OriginalFileName,
                    document.FileType,
                    document.FileSize));
        }
        catch (FileNotFoundException exception)
        {
            _logger.LogError(
                exception,
                "Stored content is missing for document {DocumentId}.",
                documentId);
            return DocumentOperationResult<DocumentContent>.Failure(
                DocumentOperationStatus.Failure,
                "The document content is temporarily unavailable. Contact an administrator.");
        }
        catch (IOException exception)
        {
            _logger.LogError(exception, "Reading document {DocumentId} failed.", documentId);
            return DocumentOperationResult<DocumentContent>.Failure(
                DocumentOperationStatus.Failure,
                "The document content could not be read. Retry or contact an administrator.");
        }
        catch (Exception exception) when (exception is UnauthorizedAccessException or ArgumentException)
        {
            _logger.LogError(exception, "Accessing stored content failed for document {DocumentId}.", documentId);
            return DocumentOperationResult<DocumentContent>.Failure(
                DocumentOperationStatus.Failure,
                "The document content could not be accessed. Contact an administrator.");
        }
    }

    private async Task<byte[]> ReadBoundedAsync(Stream fileStream, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(fileStream);
        using var buffer = new MemoryStream();
        var chunk = new byte[81920];
        while (true)
        {
            var bytesRead = await fileStream.ReadAsync(chunk, cancellationToken);
            if (bytesRead == 0)
            {
                break;
            }

            if (buffer.Length + bytesRead > DocumentFileValidator.MaximumFileSizeBytes)
            {
                throw new DocumentTooLargeException();
            }

            await buffer.WriteAsync(chunk.AsMemory(0, bytesRead), cancellationToken);
        }

        return buffer.ToArray();
    }

    private async Task<bool> CleanupIncompleteUploadAsync(Document? document, string? storedPath)
    {
        if (document is not null)
        {
            _context.Entry(document).State = EntityState.Detached;
        }

        if (storedPath is null)
        {
            return false;
        }

        try
        {
            await _fileStorage.DeleteAsync(storedPath, CancellationToken.None);
            return false;
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException or ArgumentException)
        {
            _logger.LogError(exception, "Failed to clean up incomplete document content after upload failure.");
            return true;
        }
    }

    private static string? ValidateMetadata(UploadDocumentRequest request)
    {
        if (string.IsNullOrWhiteSpace(request.Title))
        {
            return "A document title is required.";
        }

        if (request.Title.Trim().Length > 255)
        {
            return "The document title must be 255 characters or fewer.";
        }

        if (!Categories.Contains(request.Category))
        {
            return "Select a valid document category.";
        }

        if (request.Description?.Length > 2000)
        {
            return "The description must be 2,000 characters or fewer.";
        }

        if (request.ProjectId is <= 0)
        {
            return "The selected project is invalid.";
        }

        if (request.Tags is null || request.Tags.Any(tag => tag is null || tag.Trim().Length > 100))
        {
            return "Each tag must be 100 characters or fewer.";
        }

        return null;
    }

    private static string NormalizeTag(string tag) =>
        tag.Normalize(NormalizationForm.FormKC).ToLowerInvariant();

    private static DocumentListItem ToListItem(Document document, string? projectName) =>
        new(
            document.DocumentId,
            document.Title,
            document.Category,
            document.UploadedAt,
            document.FileSize,
            projectName,
            document.OriginalFileName,
            document.FileType,
            Convert.ToBase64String(document.Revision));

    private sealed class DocumentTooLargeException : IOException
    {
    }
}
