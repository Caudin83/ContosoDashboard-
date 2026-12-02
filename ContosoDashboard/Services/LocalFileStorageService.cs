using System.Text.RegularExpressions;

namespace ContosoDashboard.Services;

public sealed class LocalFileStorageService : IFileStorageService
{
    private static readonly Regex GuidFileNamePattern =
        new(@"^[0-9a-f]{32}\.[a-z0-9]{2,5}$", RegexOptions.Compiled | RegexOptions.IgnoreCase);

    private readonly string _rootPath;

    public LocalFileStorageService(IWebHostEnvironment environment, IConfiguration configuration)
    {
        var configuredRoot = configuration["FileStorage:RootPath"];
        _rootPath = Path.GetFullPath(string.IsNullOrWhiteSpace(configuredRoot)
            ? Path.Combine(environment.ContentRootPath, "AppData", "uploads")
            : Path.IsPathRooted(configuredRoot)
                ? configuredRoot
                : Path.Combine(environment.ContentRootPath, configuredRoot));

        var webRoot = Path.GetFullPath(environment.WebRootPath ?? Path.Combine(environment.ContentRootPath, "wwwroot"));
        var relativeToWebRoot = Path.GetRelativePath(webRoot, _rootPath);
        if (relativeToWebRoot == "."
            || (!Path.IsPathRooted(relativeToWebRoot)
                && !relativeToWebRoot.Equals("..", StringComparison.Ordinal)
                && !relativeToWebRoot.StartsWith($"..{Path.DirectorySeparatorChar}", StringComparison.Ordinal)))
        {
            throw new InvalidOperationException("The document storage root must be outside the web root.");
        }

        Directory.CreateDirectory(_rootPath);
    }

    public async Task<string> UploadAsync(
        Stream fileStream,
        int userId,
        int? projectId,
        string extension,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(fileStream);
        if (userId <= 0)
        {
            throw new ArgumentOutOfRangeException(nameof(userId));
        }

        if (projectId is <= 0)
        {
            throw new ArgumentOutOfRangeException(nameof(projectId));
        }

        extension = extension.StartsWith('.') ? extension.ToLowerInvariant() : $".{extension.ToLowerInvariant()}";
        if (!DocumentFileTypes.TryGetContentType(extension, out _))
        {
            throw new ArgumentException("The file extension is not supported.", nameof(extension));
        }

        var folder = projectId.HasValue ? projectId.Value.ToString() : "personal";
        var fileName = $"{Guid.NewGuid():N}{extension}";
        var relativePath = $"{userId}/{folder}/{fileName}";
        var fullPath = ResolvePath(relativePath);
        Directory.CreateDirectory(Path.GetDirectoryName(fullPath)!);

        try
        {
            await using var destination = new FileStream(
                fullPath,
                FileMode.CreateNew,
                FileAccess.Write,
                FileShare.None,
                bufferSize: 81920,
                useAsync: true);
            await fileStream.CopyToAsync(destination, cancellationToken);
            await destination.FlushAsync(cancellationToken);
            destination.Flush(flushToDisk: true);
            return relativePath;
        }
        catch (Exception uploadException)
        {
            try
            {
                if (File.Exists(fullPath))
                {
                    File.Delete(fullPath);
                }
            }
            catch (Exception cleanupException)
            {
                throw new AggregateException(
                    "The file upload failed and its incomplete file could not be removed.",
                    uploadException,
                    cleanupException);
            }

            throw;
        }
    }

    public Task DeleteAsync(string filePath, CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        var fullPath = ResolvePath(filePath);
        if (File.Exists(fullPath))
        {
            File.Delete(fullPath);
        }

        return Task.CompletedTask;
    }

    public Task<Stream> DownloadAsync(
        string filePath,
        CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        var fullPath = ResolvePath(filePath);
        Stream stream = new FileStream(
            fullPath,
            FileMode.Open,
            FileAccess.Read,
            FileShare.Read,
            bufferSize: 81920,
            useAsync: true);
        return Task.FromResult(stream);
    }

    private string ResolvePath(string relativePath)
    {
        if (string.IsNullOrWhiteSpace(relativePath) || Path.IsPathRooted(relativePath))
        {
            throw new ArgumentException("The stored file reference is invalid.", nameof(relativePath));
        }

        var segments = relativePath.Replace('\\', '/').Split('/');
        if (segments.Length != 3
            || !int.TryParse(segments[0], out var userId)
            || userId <= 0
            || (segments[1] != "personal"
                && (!int.TryParse(segments[1], out var projectId) || projectId <= 0))
            || !GuidFileNamePattern.IsMatch(segments[2]))
        {
            throw new ArgumentException("The stored file reference is invalid.", nameof(relativePath));
        }

        var extension = Path.GetExtension(segments[2]);
        if (!DocumentFileTypes.TryGetContentType(extension, out _))
        {
            throw new ArgumentException("The stored file reference is invalid.", nameof(relativePath));
        }

        var fullPath = Path.GetFullPath(Path.Combine(_rootPath, segments[0], segments[1], segments[2]));
        var relativeToRoot = Path.GetRelativePath(_rootPath, fullPath);
        if (relativeToRoot == ".."
            || relativeToRoot.StartsWith($"..{Path.DirectorySeparatorChar}", StringComparison.Ordinal)
            || Path.IsPathRooted(relativeToRoot))
        {
            throw new ArgumentException("The stored file reference is invalid.", nameof(relativePath));
        }

        return fullPath;
    }
}
