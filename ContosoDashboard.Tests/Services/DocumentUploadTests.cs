using ContosoDashboard.Data;
using ContosoDashboard.Models;
using ContosoDashboard.Services;
using ContosoDashboard.Tests.Infrastructure;
using Microsoft.AspNetCore.Hosting;
using Microsoft.Extensions.Configuration;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Diagnostics;
using Microsoft.Extensions.Logging.Abstractions;
using Xunit;

namespace ContosoDashboard.Tests.Services;

public sealed class DocumentUploadTests : IAsyncLifetime
{
    private readonly LocalDbFixture _database = new();
    private readonly TemporaryStorageFixture _storage = new();
    private ApplicationDbContext _context = null!;
    private IFileStorageService _fileStorage = null!;
    private DocumentService _documentService = null!;

    public async Task InitializeAsync()
    {
        await _database.InitializeAsync();
        await _storage.InitializeAsync();
        _context = CreateContext();
        await new DatabaseBootstrapper(_context, NullLogger<DatabaseBootstrapper>.Instance).InitializeAsync();
        _fileStorage = CreateFileStorage();
        _documentService = CreateService(_context, _fileStorage);
    }

    public async Task DisposeAsync()
    {
        await _context.DisposeAsync();
        await _storage.DisposeAsync();
        await _database.DisposeAsync();
    }

    [Fact]
    public async Task UploadStoresMetadataAndDownloadsIdenticalBytes()
    {
        var bytes = "%PDF-1.7\nsample document"u8.ToArray();
        var upload = await _documentService.UploadAsync(
            new UploadDocumentRequest("Quarterly report", "A test report", "Reports", null, []),
            "report.pdf",
            new MemoryStream(bytes),
            bytes.Length,
            requestingUserId: 4);

        Assert.True(upload.Succeeded, upload.Message);
        Assert.NotNull(upload.Value);
        var documents = await _documentService.GetMyDocumentsAsync(requestingUserId: 4);
        var document = Assert.Single(documents);
        Assert.Equal("Quarterly report", document.Title);
        Assert.Equal("Reports", document.Category);
        Assert.Equal(bytes.Length, document.FileSize);

        var content = await _documentService.GetContentAsync(document.DocumentId, requestingUserId: 4);
        Assert.True(content.Succeeded, content.Message);
        await using var downloaded = content.Value!.Stream;
        using var buffer = new MemoryStream();
        await downloaded.CopyToAsync(buffer);
        Assert.Equal(bytes, buffer.ToArray());
        Assert.Equal("report.pdf", content.Value.OriginalFileName);
    }

    [Fact]
    public async Task DuplicateOriginalNamesRemainIndependentAndInvalidMetadataCreatesNoFile()
    {
        var bytes = "%PDF-1.7\nsample"u8.ToArray();
        var first = await _documentService.UploadAsync(
            new UploadDocumentRequest("First", null, "Reports", null, []),
            "same.pdf",
            new MemoryStream(bytes),
            bytes.Length,
            requestingUserId: 4);
        var second = await _documentService.UploadAsync(
            new UploadDocumentRequest("Second", null, "Reports", null, []),
            "same.pdf",
            new MemoryStream(bytes),
            bytes.Length,
            requestingUserId: 4);
        var invalid = await _documentService.UploadAsync(
            new UploadDocumentRequest("  ", null, "Reports", null, []),
            "invalid.pdf",
            new MemoryStream(bytes),
            bytes.Length,
            requestingUserId: 4);

        Assert.True(first.Succeeded, first.Message);
        Assert.True(second.Succeeded, second.Message);
        Assert.NotEqual(first.Value!.DocumentId, second.Value!.DocumentId);
        var storedPaths = await _context.Documents.Select(document => document.FilePath).ToListAsync();
        Assert.Equal(2, storedPaths.Distinct(StringComparer.Ordinal).Count());
        Assert.Equal(DocumentOperationStatus.ValidationError, invalid.Status);
        Assert.Equal(2, await _context.Documents.CountAsync());
        Assert.Equal(2, Directory.GetFiles(_storage.RootPath, "*.pdf", SearchOption.AllDirectories).Length);
    }

    [Fact]
    public async Task FailedMetadataSaveRemovesContentAndDoesNotCreateDocument()
    {
        await _context.DisposeAsync();
        var failingContext = CreateContext(new FailDocumentInsertInterceptor());
        var failingService = CreateService(failingContext, _fileStorage);
        var bytes = "%PDF-1.7\nsample"u8.ToArray();

        var result = await failingService.UploadAsync(
            new UploadDocumentRequest("Save failure", null, "Reports", null, []),
            "save-failure.pdf",
            new MemoryStream(bytes),
            bytes.Length,
            requestingUserId: 4);

        Assert.Equal(DocumentOperationStatus.Failure, result.Status);
        Assert.Equal(0, await failingContext.Documents.CountAsync());
        Assert.Empty(Directory.GetFiles(_storage.RootPath, "*", SearchOption.AllDirectories));
        await failingContext.DisposeAsync();
        _context = CreateContext();
    }

    private ApplicationDbContext CreateContext(SaveChangesInterceptor? interceptor = null)
    {
        var optionsBuilder = new DbContextOptionsBuilder<ApplicationDbContext>()
            .UseSqlServer(_database.ConnectionString);
        if (interceptor is not null)
        {
            optionsBuilder.AddInterceptors(interceptor);
        }

        return new ApplicationDbContext(optionsBuilder.Options);
    }

    private IFileStorageService CreateFileStorage()
    {
        var environment = new TestWebHostEnvironment
        {
            ContentRootPath = _storage.RootPath,
            WebRootPath = Path.Combine(_storage.RootPath, "wwwroot")
        };
        Directory.CreateDirectory(environment.WebRootPath);
        var configuration = new ConfigurationBuilder()
            .AddInMemoryCollection(new Dictionary<string, string?>
            {
                ["FileStorage:RootPath"] = "uploads"
            })
            .Build();
        return new LocalFileStorageService(environment, configuration);
    }

    private DocumentService CreateService(ApplicationDbContext context, IFileStorageService storage) =>
        new(
            context,
            storage,
            new DocumentAuthorizationService(context),
            new DocumentFileValidator(),
            new SimulatedMalwareScanner(),
            NullLogger<DocumentService>.Instance);

    private sealed class FailDocumentInsertInterceptor : SaveChangesInterceptor
    {
        public override ValueTask<InterceptionResult<int>> SavingChangesAsync(
            DbContextEventData eventData,
            InterceptionResult<int> result,
            CancellationToken cancellationToken = default)
        {
            if (eventData.Context?.ChangeTracker.Entries<Document>()
                .Any(entry => entry.State == EntityState.Added) == true)
            {
                throw new DbUpdateException("Injected metadata save failure.");
            }

            return base.SavingChangesAsync(eventData, result, cancellationToken);
        }
    }
}
