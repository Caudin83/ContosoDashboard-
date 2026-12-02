using ContosoDashboard.Data;
using ContosoDashboard.Models;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Data.SqlClient;
using ContosoDashboard.Tests.Infrastructure;
using Xunit;

namespace ContosoDashboard.Tests.Data;

public sealed class DatabaseBootstrapTests : IAsyncLifetime
{
    private readonly LocalDbFixture _fixture = new();

    public Task InitializeAsync() => _fixture.InitializeAsync();

    public Task DisposeAsync() => _fixture.DisposeAsync();

    [Fact]
    public async Task FreshDatabase_AppliesMigrationsAndCreatesDocumentTables()
    {
        await using var context = CreateContext();

        var bootstrapper = new DatabaseBootstrapper(context, NullLogger<DatabaseBootstrapper>.Instance);
        await bootstrapper.InitializeAsync();

        Assert.True(await context.Database.CanConnectAsync());
        Assert.Contains("Documents", await GetTablesAsync(context));
        Assert.Contains("DocumentTags", await GetTablesAsync(context));
        Assert.Contains("DocumentShares", await GetTablesAsync(context));
    }

    [Fact]
    public async Task ExistingEnsureCreatedSchema_IsBaselinedWithoutLosingRows()
    {
        await using (var context = CreateContext())
        {
            var migrator = context.GetService<IMigrator>();
            await migrator.MigrateAsync(DatabaseBootstrapper.LegacyBaselineMigration);
            context.Users.Add(new User
            {
                Email = "preserved@contoso.com",
                DisplayName = "Preserved User",
                Department = "Training",
                Role = UserRole.Employee
            });
            await context.SaveChangesAsync();

            var connectionString = context.Database.GetConnectionString()!;
            await DropMigrationHistoryAsync(connectionString);
        }

        await using var upgradedContext = CreateContext();
        var upgrade = new DatabaseBootstrapper(upgradedContext, NullLogger<DatabaseBootstrapper>.Instance);
        await upgrade.InitializeAsync();

        Assert.Equal("Preserved User", await upgradedContext.Users
            .Where(user => user.Email == "preserved@contoso.com")
            .Select(user => user.DisplayName)
            .SingleAsync());
        Assert.Contains("Documents", await GetTablesAsync(upgradedContext));
    }

    [Fact]
    public async Task PartialUnknownSchema_FailsWithoutApplyingMigrations()
    {
        var connectionString = _fixture.ConnectionString;
        await using (var connection = new SqlConnection(connectionString))
        {
            await connection.OpenAsync();
            await using var command = connection.CreateCommand();
            command.CommandText = "CREATE TABLE [UnexpectedTable] ([Id] int NOT NULL)";
            await command.ExecuteNonQueryAsync();
        }

        await using var context = CreateContext();
        var bootstrapper = new DatabaseBootstrapper(context, NullLogger<DatabaseBootstrapper>.Instance);

        await Assert.ThrowsAsync<InvalidOperationException>(() => bootstrapper.InitializeAsync());
        Assert.DoesNotContain("Documents", await GetTablesAsync(context));
    }

    [Fact]
    public async Task TaskDocumentLink_RequiresSameNonNullProject()
    {
        await using var context = CreateContext();
        await new DatabaseBootstrapper(context, NullLogger<DatabaseBootstrapper>.Instance).InitializeAsync();
        var document = new Document
        {
            Title = "Personal document",
            Category = "Reports",
            OriginalFileName = "personal.pdf",
            FilePath = "4/personal.pdf",
            FileType = "application/pdf",
            FileSize = 10,
            UploadedByUserId = 4,
            ProjectId = null
        };
        context.Documents.Add(document);
        await context.SaveChangesAsync();

        context.TaskDocumentLinks.Add(new TaskDocumentLink
        {
            TaskId = 1,
            DocumentId = document.DocumentId
        });

        await Assert.ThrowsAsync<DbUpdateException>(() => context.SaveChangesAsync());
    }

    private ApplicationDbContext CreateContext()
    {
        var options = new DbContextOptionsBuilder<ApplicationDbContext>()
            .UseSqlServer(_fixture.ConnectionString)
            .Options;
        return new ApplicationDbContext(options);
    }

    private static async Task<HashSet<string>> GetTablesAsync(ApplicationDbContext context)
    {
        var tables = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        var connection = context.Database.GetDbConnection();
        await context.Database.OpenConnectionAsync();
        try
        {
            await using var command = connection.CreateCommand();
            command.CommandText = "SELECT TABLE_NAME FROM INFORMATION_SCHEMA.TABLES WHERE TABLE_TYPE = 'BASE TABLE'";
            await using var reader = await command.ExecuteReaderAsync();
            while (await reader.ReadAsync())
            {
                tables.Add(reader.GetString(0));
            }
        }
        finally
        {
            await context.Database.CloseConnectionAsync();
        }

        return tables;
    }

    private static async Task DropMigrationHistoryAsync(string connectionString)
    {
        await using var connection = new SqlConnection(connectionString);
        await connection.OpenAsync();
        await using var command = connection.CreateCommand();
        command.CommandText = "DROP TABLE [__EFMigrationsHistory]";
        await command.ExecuteNonQueryAsync();
    }
}
