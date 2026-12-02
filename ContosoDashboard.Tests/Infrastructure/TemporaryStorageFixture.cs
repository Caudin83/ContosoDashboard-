using Xunit;

namespace ContosoDashboard.Tests.Infrastructure;

public sealed class TemporaryStorageFixture : IAsyncLifetime
{
    private const string DirectoryPrefix = "ContosoDashboardTests_";
    private readonly string _directoryName = $"{DirectoryPrefix}{Guid.NewGuid():N}";

    public string RootPath => Path.Combine(Path.GetTempPath(), _directoryName);

    public Task InitializeAsync()
    {
        Directory.CreateDirectory(RootPath);
        return Task.CompletedTask;
    }

    public Task DisposeAsync()
    {
        var fullPath = Path.GetFullPath(RootPath);
        var expectedParent = Path.GetFullPath(Path.GetTempPath());
        if (!fullPath.StartsWith(expectedParent, StringComparison.OrdinalIgnoreCase)
            || !Path.GetFileName(fullPath).StartsWith(DirectoryPrefix, StringComparison.Ordinal))
        {
            throw new InvalidOperationException("Refusing to clean up a path outside the test fixture namespace.");
        }

        if (Directory.Exists(fullPath))
        {
            Directory.Delete(fullPath, recursive: true);
        }

        return Task.CompletedTask;
    }
}
