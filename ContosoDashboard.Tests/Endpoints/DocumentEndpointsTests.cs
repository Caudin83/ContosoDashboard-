using System.Net;
using Microsoft.AspNetCore.Mvc.Testing;
using ContosoDashboard.Data;
using ContosoDashboard.Models;
using ContosoDashboard.Services;
using ContosoDashboard.Tests.Infrastructure;
using Microsoft.Extensions.DependencyInjection;
using Xunit;

namespace ContosoDashboard.Tests.Endpoints;

public sealed class DocumentEndpointsTests : IAsyncLifetime
{
    private readonly LocalDbFixture _database = new();
    private readonly TemporaryStorageFixture _storage = new();
    private ContosoWebApplicationFactory _factory = null!;
    private HttpClient _client = null!;
    private int _documentId;
    private readonly byte[] _content = "%PDF-1.7\nendpoint test"u8.ToArray();

    public async Task InitializeAsync()
    {
        await _database.InitializeAsync();
        await _storage.InitializeAsync();
        var uploadRoot = Path.Combine(_storage.RootPath, "uploads");
        _factory = new ContosoWebApplicationFactory(_database.ConnectionString, uploadRoot);
        _client = _factory.CreateClient(new WebApplicationFactoryClientOptions
        {
            AllowAutoRedirect = false
        });

        using var scope = _factory.Services.CreateScope();
        var documents = scope.ServiceProvider.GetRequiredService<IDocumentService>();
        var result = await documents.UploadAsync(
            new UploadDocumentRequest("Endpoint fixture", null, "Reports", null, []),
            "endpoint.pdf",
            new MemoryStream(_content),
            _content.Length,
            requestingUserId: 4);
        Assert.True(result.Succeeded, result.Message);
        _documentId = result.Value!.DocumentId;
    }

    public async Task DisposeAsync()
    {
        _client.Dispose();
        await _factory.DisposeAsync();
        await _storage.DisposeAsync();
        await _database.DisposeAsync();
    }

    [Fact]
    public async Task ContentRoutesRequireAuthentication()
    {
        using var response = await _client.GetAsync($"/documents/{_documentId}/download");

        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
    }

    [Fact]
    public async Task OwnerCanDownloadExactBytesWithAttachmentFilename()
    {
        using var request = AuthenticatedRequest($"/documents/{_documentId}/download", userId: 4);
        using var response = await _client.SendAsync(request);
        var body = await response.Content.ReadAsByteArrayAsync();

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Equal(_content, body);
        Assert.Equal("attachment", response.Content.Headers.ContentDisposition?.DispositionType);
        Assert.Contains(
            "endpoint.pdf",
            response.Content.Headers.ContentDisposition?.ToString() ?? string.Empty,
            StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public async Task UnauthorizedUserReceivesNonDisclosingNotFound()
    {
        using var request = AuthenticatedRequest($"/documents/{_documentId}/download", userId: 2);
        using var response = await _client.SendAsync(request);

        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
        var body = await response.Content.ReadAsStringAsync();
        Assert.DoesNotContain("Endpoint fixture", body, StringComparison.Ordinal);
    }

    [Fact]
    public async Task OwnerCanPreviewSupportedPdfInline()
    {
        using var request = AuthenticatedRequest($"/documents/{_documentId}/preview", userId: 4);
        using var response = await _client.SendAsync(request);
        var body = await response.Content.ReadAsByteArrayAsync();

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Equal(_content, body);
        Assert.Equal("inline", response.Content.Headers.ContentDisposition?.DispositionType);
        Assert.Equal("application/pdf", response.Content.Headers.ContentType?.MediaType);
    }

    [Fact]
    public async Task ExplicitlySharedReaderCanDownloadDocument()
    {
        using (var scope = _factory.Services.CreateScope())
        {
            var context = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
            context.DocumentShares.Add(new DocumentShare
            {
                DocumentId = _documentId,
                GrantedByUserId = 4,
                RecipientUserId = 2
            });
            await context.SaveChangesAsync();
        }

        using var request = AuthenticatedRequest($"/documents/{_documentId}/download", userId: 2);
        using var response = await _client.SendAsync(request);
        var body = await response.Content.ReadAsByteArrayAsync();

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Equal(_content, body);
    }

    [Fact]
    public async Task OwnerCanPreviewSupportedImageInline()
    {
        var image = new byte[] { 0xFF, 0xD8, 0xFF, 0xD9 };
        var documentId = await UploadDocumentAsync("preview.jpg", image);
        using var request = AuthenticatedRequest($"/documents/{documentId}/preview", userId: 4);
        using var response = await _client.SendAsync(request);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Equal(image, await response.Content.ReadAsByteArrayAsync());
        Assert.Equal("image/jpeg", response.Content.Headers.ContentType?.MediaType);
        Assert.Equal("inline", response.Content.Headers.ContentDisposition?.DispositionType);
    }

    [Fact]
    public async Task UnsupportedPreviewReturns415()
    {
        var documentId = await UploadDocumentAsync("notes.txt", "training notes"u8.ToArray());
        using var request = AuthenticatedRequest($"/documents/{documentId}/preview", userId: 4);
        using var response = await _client.SendAsync(request);

        Assert.Equal(HttpStatusCode.UnsupportedMediaType, response.StatusCode);
    }

    private async Task<int> UploadDocumentAsync(string fileName, byte[] content)
    {
        using var scope = _factory.Services.CreateScope();
        var documents = scope.ServiceProvider.GetRequiredService<IDocumentService>();
        var result = await documents.UploadAsync(
            new UploadDocumentRequest("Additional fixture", null, "Reports", null, []),
            fileName,
            new MemoryStream(content),
            content.Length,
            requestingUserId: 4);

        Assert.True(result.Succeeded, result.Message);
        return result.Value!.DocumentId;
    }

    private static HttpRequestMessage AuthenticatedRequest(string path, int userId)
    {
        var request = new HttpRequestMessage(HttpMethod.Get, path);
        request.Headers.Add("X-Test-UserId", userId.ToString());
        return request;
    }
}
