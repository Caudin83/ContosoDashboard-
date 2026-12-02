using System.Data.Common;
using ContosoDashboard.Models;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Storage;

namespace ContosoDashboard.Data;

public sealed class DatabaseBootstrapper
{
    public const string LegacyBaselineMigration = "20261202171715_LegacySchemaBaseline";

    private static readonly IReadOnlyDictionary<string, string[]> LegacyColumns =
        new Dictionary<string, string[]>(StringComparer.OrdinalIgnoreCase)
        {
            ["Users"] =
            [
                "UserId", "Email", "DisplayName", "Department", "JobTitle", "Role",
                "ProfilePhotoUrl", "AvailabilityStatus", "CreatedDate", "LastLoginDate",
                "PhoneNumber", "EmailNotificationsEnabled", "InAppNotificationsEnabled"
            ],
            ["Projects"] =
            [
                "ProjectId", "Name", "Description", "ProjectManagerId", "StartDate",
                "TargetCompletionDate", "Status", "CreatedDate", "UpdatedDate"
            ],
            ["Tasks"] =
            [
                "TaskId", "Title", "Description", "Priority", "Status", "DueDate",
                "AssignedUserId", "CreatedByUserId", "ProjectId", "CreatedDate", "UpdatedDate"
            ],
            ["TaskComments"] = ["CommentId", "TaskId", "UserId", "CommentText", "CreatedDate"],
            ["Notifications"] =
            [
                "NotificationId", "UserId", "Title", "Message", "Type", "Priority",
                "IsRead", "CreatedDate"
            ],
            ["ProjectMembers"] = ["ProjectMemberId", "ProjectId", "UserId", "Role", "AssignedDate"],
            ["Announcements"] =
            [
                "AnnouncementId", "Title", "Content", "CreatedByUserId", "PublishDate",
                "ExpiryDate", "IsActive"
            ]
        };

    private readonly ApplicationDbContext _context;
    private readonly ILogger<DatabaseBootstrapper> _logger;

    public DatabaseBootstrapper(
        ApplicationDbContext context,
        ILogger<DatabaseBootstrapper> logger)
    {
        _context = context;
        _logger = logger;
    }

    public async Task InitializeAsync(CancellationToken cancellationToken = default)
    {
        try
        {
            if (!await _context.Database.CanConnectAsync(cancellationToken))
            {
                await _context.Database.MigrateAsync(cancellationToken);
                return;
            }

            var appliedMigrations = await _context.Database
                .GetAppliedMigrationsAsync(cancellationToken);
            if (appliedMigrations.Any())
            {
                await _context.Database.MigrateAsync(cancellationToken);
                return;
            }

            var existingSchema = await ReadExistingSchemaAsync(cancellationToken);
            if (existingSchema.Count == 0)
            {
                await _context.Database.MigrateAsync(cancellationToken);
                return;
            }

            ValidateLegacySchema(existingSchema);
            await StampLegacyBaselineAsync(cancellationToken);
            await _context.Database.MigrateAsync(cancellationToken);
        }
        catch (Exception exception)
        {
            _logger.LogError(exception, "Database initialization or migration failed.");
            throw;
        }
    }

    private async Task<Dictionary<string, HashSet<string>>> ReadExistingSchemaAsync(
        CancellationToken cancellationToken)
    {
        var schema = new Dictionary<string, HashSet<string>>(StringComparer.OrdinalIgnoreCase);
        var connection = _context.Database.GetDbConnection();
        await _context.Database.OpenConnectionAsync(cancellationToken);
        try
        {
            await using var command = connection.CreateCommand();
            command.CommandText =
                """
                SELECT TABLE_NAME, COLUMN_NAME
                FROM INFORMATION_SCHEMA.COLUMNS
                WHERE TABLE_SCHEMA = 'dbo'
                  AND TABLE_NAME <> '__EFMigrationsHistory'
                """;
            await using var reader = await command.ExecuteReaderAsync(cancellationToken);
            while (await reader.ReadAsync(cancellationToken))
            {
                var tableName = reader.GetString(0);
                var columnName = reader.GetString(1);
                if (!schema.TryGetValue(tableName, out var columns))
                {
                    columns = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
                    schema.Add(tableName, columns);
                }

                columns.Add(columnName);
            }
        }
        finally
        {
            await _context.Database.CloseConnectionAsync();
        }

        return schema;
    }

    private static void ValidateLegacySchema(
        IReadOnlyDictionary<string, HashSet<string>> existingSchema)
    {
        var missingTables = LegacyColumns.Keys
            .Where(table => !existingSchema.ContainsKey(table))
            .ToArray();
        if (missingTables.Length > 0)
        {
            throw new InvalidOperationException(
                $"The database has no migration history and does not match the known ContosoDashboard schema. Missing tables: {string.Join(", ", missingTables)}. No database changes were applied.");
        }

        var missingColumns = LegacyColumns
            .SelectMany(expected => expected.Value
                .Where(column => !existingSchema[expected.Key].Contains(column))
                .Select(column => $"{expected.Key}.{column}"))
            .ToArray();
        if (missingColumns.Length > 0)
        {
            throw new InvalidOperationException(
                $"The database has no migration history and does not match the known ContosoDashboard schema. Missing columns: {string.Join(", ", missingColumns)}. No database changes were applied.");
        }
    }

    private async Task StampLegacyBaselineAsync(CancellationToken cancellationToken)
    {
        var version = typeof(DbContext).Assembly.GetName().Version
            ?? throw new InvalidOperationException("Could not determine the Entity Framework Core product version.");
        var productVersion = version.ToString(3);

        await using var transaction = await _context.Database.BeginTransactionAsync(cancellationToken);
        var command = _context.Database.GetDbConnection().CreateCommand();
        await using (command)
        {
            command.Transaction = transaction.GetDbTransaction();
            command.CommandText =
                """
                IF OBJECT_ID(N'[dbo].[__EFMigrationsHistory]', N'U') IS NULL
                BEGIN
                    CREATE TABLE [dbo].[__EFMigrationsHistory] (
                        [MigrationId] nvarchar(150) NOT NULL,
                        [ProductVersion] nvarchar(32) NOT NULL,
                        CONSTRAINT [PK___EFMigrationsHistory] PRIMARY KEY ([MigrationId])
                    );
                END;

                IF NOT EXISTS (
                    SELECT 1 FROM [dbo].[__EFMigrationsHistory]
                    WHERE [MigrationId] = @migrationId
                )
                BEGIN
                    INSERT INTO [dbo].[__EFMigrationsHistory] ([MigrationId], [ProductVersion])
                    VALUES (@migrationId, @productVersion);
                END;
                """;
            AddParameter(command, "@migrationId", LegacyBaselineMigration);
            AddParameter(command, "@productVersion", productVersion);
            await command.ExecuteNonQueryAsync(cancellationToken);
        }

        await transaction.CommitAsync(cancellationToken);
        _logger.LogInformation(
            "Recorded the legacy ContosoDashboard schema baseline without modifying existing data.");
    }

    private static void AddParameter(DbCommand command, string name, string value)
    {
        var parameter = command.CreateParameter();
        parameter.ParameterName = name;
        parameter.Value = value;
        command.Parameters.Add(parameter);
    }
}
