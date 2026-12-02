using Microsoft.Data.SqlClient;
using Xunit;

namespace ContosoDashboard.Tests.Infrastructure;

public sealed class LocalDbFixture : IAsyncLifetime
{
    private const string DatabasePrefix = "ContosoDashboardTests_";
    private readonly string _databaseName = $"{DatabasePrefix}{Guid.NewGuid():N}";

    public string ConnectionString => new SqlConnectionStringBuilder
    {
        DataSource = @"(localdb)\mssqllocaldb",
        InitialCatalog = _databaseName,
        IntegratedSecurity = true,
        MultipleActiveResultSets = true,
        TrustServerCertificate = true
    }.ConnectionString;

    public async Task InitializeAsync()
    {
        var masterConnectionString = new SqlConnectionStringBuilder(ConnectionString)
        {
            InitialCatalog = "master"
        }.ConnectionString;

        await using var connection = new SqlConnection(masterConnectionString);
        await connection.OpenAsync();
        await using var command = connection.CreateCommand();
        command.CommandText = $"CREATE DATABASE [{_databaseName}]";
        await command.ExecuteNonQueryAsync();
    }

    public async Task DisposeAsync()
    {
        if (!_databaseName.StartsWith(DatabasePrefix, StringComparison.Ordinal))
        {
            throw new InvalidOperationException("Refusing to clean up a database outside the test fixture namespace.");
        }

        var masterConnectionString = new SqlConnectionStringBuilder(ConnectionString)
        {
            InitialCatalog = "master"
        }.ConnectionString;

        await using var connection = new SqlConnection(masterConnectionString);
        await connection.OpenAsync();
        await using var command = connection.CreateCommand();
        command.CommandText = $"ALTER DATABASE [{_databaseName}] SET SINGLE_USER WITH ROLLBACK IMMEDIATE; DROP DATABASE [{_databaseName}]";
        await command.ExecuteNonQueryAsync();
    }
}
