using Credible.Server.DataAccess.ProviderContexts;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;
using Microsoft.Extensions.Configuration;

namespace Credible.Server.Tests.DataAccess;

/// <summary>
/// The AddSecretVersions migration makes the existing values their first version.
/// </summary>
public class SecretVersionMigrationTest : IAsyncDisposable
{
    private const string Before = "20261128193356_AddTransformFolders";
    private const string Migration = "20261128201746_AddSecretVersions";

    private readonly SqliteConnection _connection = new("Data Source=:memory:");
    private SqliteDbContext _dbContext = null!;

    [Before(Test)]
    public async Task SetUpAsync()
    {
        await _connection.OpenAsync();
        var options = new DbContextOptionsBuilder<SqliteDbContext>().UseSqlite(_connection).Options;
        _dbContext = new SqliteDbContext(options, new ConfigurationBuilder().Build());

        await _dbContext.GetService<IMigrator>().MigrateAsync(Before);

        // a value secret with a default and an override, and a file secret
        await ExecuteAsync(
            """
            INSERT INTO "Folder" ("Id", "Name", "SortOrder", "Created", "Creator", "Modified", "Modifier", "Uid")
            VALUES (1, 'Apps', 0, 0, 'test', 0, 'test', '00000000-0000-0000-0000-000000000001');
            INSERT INTO "Environment" ("Id", "Name", "NormalizedName", "SortOrder", "Created", "Creator", "Modified", "Modifier", "Uid")
            VALUES (1, 'staging', 'STAGING', 0, 0, 'test', 0, 'test', '00000000-0000-0000-0000-000000000002');
            INSERT INTO "Secret" ("Id", "FolderId", "Name", "Kind", "Created", "Creator", "Modified", "Modifier", "Uid")
            VALUES (1, 1, 'Db', 0, 0, 'a', 0, 'a', '00000000-0000-0000-0000-000000000011'),
                   (2, 1, 'Cert', 1, 0, 'a', 0, 'a', '00000000-0000-0000-0000-000000000012');
            INSERT INTO "SecretValue" ("SecretId", "EnvironmentId", "Value", "Content", "FileName", "ContentType", "Created", "Creator", "Modified", "Modifier", "Uid")
            VALUES (1, NULL, 'default', NULL, NULL, NULL, 0, 'a', 0, 'b', '00000000-0000-0000-0000-000000000021'),
                   (1, 1, 'staging', NULL, NULL, NULL, 0, 'a', 0, 'c', '00000000-0000-0000-0000-000000000022'),
                   (2, NULL, NULL, X'01', 'a.pfx', 'application/x-pkcs12', 0, 'a', 0, 'a', '00000000-0000-0000-0000-000000000023');
            """
        );

        await _dbContext.GetService<IMigrator>().MigrateAsync(Migration);
    }

    public async ValueTask DisposeAsync()
    {
        await _dbContext.DisposeAsync();
        await _connection.DisposeAsync();
        GC.SuppressFinalize(this);
    }

    [Test]
    public async Task ExistingValues_AreVersionOne()
    {
        var values = await _dbContext.SecretValues.Select(v => v.Version).ToListAsync();

        await Assert.That(values).IsEquivalentTo([1, 1, 1]);
    }

    [Test]
    public async Task ExistingValues_AreKeptAsTheirFirstVersion_ByWhoLastChangedThem()
    {
        var versions = await _dbContext
            .SecretValueVersions.OrderBy(v => v.SecretId)
            .ThenBy(v => v.EnvironmentId)
            .Select(v => new
            {
                v.SecretId,
                v.EnvironmentId,
                v.Version,
                v.Value,
                v.FileName,
                v.Creator,
            })
            .ToListAsync();

        await Assert
            .That(versions)
            .IsEquivalentTo([
                new
                {
                    SecretId = 1L,
                    EnvironmentId = (long?)null,
                    Version = 1,
                    Value = (string?)"default",
                    FileName = (string?)null,
                    Creator = "b",
                },
                new
                {
                    SecretId = 1L,
                    EnvironmentId = (long?)1,
                    Version = 1,
                    Value = (string?)"staging",
                    FileName = (string?)null,
                    Creator = "c",
                },
                new
                {
                    SecretId = 2L,
                    EnvironmentId = (long?)null,
                    Version = 1,
                    Value = (string?)null,
                    FileName = (string?)"a.pfx",
                    Creator = "a",
                },
            ]);
    }

    private async Task ExecuteAsync(string sql)
    {
        await using var command = _connection.CreateCommand();
        command.CommandText = sql;
        await command.ExecuteNonQueryAsync();
    }
}
