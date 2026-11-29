using Credible.Server.DataAccess.ProviderContexts;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;
using Microsoft.Extensions.Configuration;

namespace Credible.Server.Tests.DataAccess;

/// <summary>
/// The UniqueFolderNames migration replaces path separators in folder and secret names and numbers the duplicates
/// among siblings.
/// </summary>
public class UniqueFolderNamesMigrationTest : IAsyncDisposable
{
    private const string Before = "20261129210219_PermissionEnvironments";
    private const string Migration = "20261129230942_UniqueFolderNames";

    private readonly SqliteConnection _connection = new("Data Source=:memory:");
    private SqliteDbContext _dbContext = null!;

    [Before(Test)]
    public async Task SetUpAsync()
    {
        await _connection.OpenAsync();
        var options = new DbContextOptionsBuilder<SqliteDbContext>().UseSqlite(_connection).Options;
        _dbContext = new SqliteDbContext(options, new ConfigurationBuilder().Build());

        await _dbContext.GetService<IMigrator>().MigrateAsync(Before);
    }

    public async ValueTask DisposeAsync()
    {
        await _dbContext.DisposeAsync();
        await _connection.DisposeAsync();
        GC.SuppressFinalize(this);
    }

    [Test]
    public async Task DuplicateFolders_AreNumbered_AmongTheirSiblingsOnly()
    {
        // three root folders named Test (in different case), and a Test under Apps that keeps its name
        await ExecuteAsync(
            """
            INSERT INTO "Folder" ("Id", "Name", "ParentId", "SortOrder", "Created", "Creator", "Modified", "Modifier", "Uid")
            VALUES (1, 'Test', NULL, 0, 0, 'a', 0, 'a', '00000000-0000-0000-0000-000000000001'),
                   (2, 'Apps', NULL, 1, 0, 'a', 0, 'a', '00000000-0000-0000-0000-000000000002'),
                   (3, 'test', NULL, 2, 0, 'a', 0, 'a', '00000000-0000-0000-0000-000000000003'),
                   (4, 'TEST', NULL, 3, 0, 'a', 0, 'a', '00000000-0000-0000-0000-000000000004'),
                   (5, 'Test', 2, 0, 0, 'a', 0, 'a', '00000000-0000-0000-0000-000000000005');
            """
        );

        await MigrateAsync();

        await Assert.That(await FolderNamesAsync()).IsEqualTo("Test|Apps|test (2)|TEST (3)|Test");
    }

    [Test]
    public async Task Separators_InFolderNames_AreReplaced_AndTheNamesTrimmed()
    {
        await ExecuteAsync(
            """
            INSERT INTO "Folder" ("Id", "Name", "ParentId", "SortOrder", "Created", "Creator", "Modified", "Modifier", "Uid")
            VALUES (1, 'Apps/Db', NULL, 0, 0, 'a', 0, 'a', '00000000-0000-0000-0000-000000000001'),
                   (2, 'C:\Temp ', NULL, 1, 0, 'a', 0, 'a', '00000000-0000-0000-0000-000000000002'),
                   (3, 'Apps-Db', NULL, 2, 0, 'a', 0, 'a', '00000000-0000-0000-0000-000000000003');
            """
        );

        await MigrateAsync();

        // the replacement makes the third a duplicate of the first
        await Assert.That(await FolderNamesAsync()).IsEqualTo("Apps-Db|C:-Temp|Apps-Db (2)");
    }

    [Test]
    public async Task Secrets_AreNumberedInTheirFolder_AndSlashesReplaced()
    {
        await ExecuteAsync(
            """
            INSERT INTO "Folder" ("Id", "Name", "ParentId", "SortOrder", "Created", "Creator", "Modified", "Modifier", "Uid")
            VALUES (1, 'Apps', NULL, 0, 0, 'a', 0, 'a', '00000000-0000-0000-0000-000000000001'),
                   (2, 'Other', NULL, 1, 0, 'a', 0, 'a', '00000000-0000-0000-0000-000000000002');
            INSERT INTO "Secret" ("Id", "FolderId", "Name", "Kind", "Created", "Creator", "Modified", "Modifier", "Uid")
            VALUES (1, 1, 'Db', 0, 0, 'a', 0, 'a', '00000000-0000-0000-0000-000000000011'),
                   (2, 1, 'db', 0, 0, 'a', 0, 'a', '00000000-0000-0000-0000-000000000012'),
                   (3, 2, 'Db', 0, 0, 'a', 0, 'a', '00000000-0000-0000-0000-000000000013'),
                   (4, 1, 'a/b', 0, 0, 'a', 0, 'a', '00000000-0000-0000-0000-000000000014');
            """
        );

        await MigrateAsync();

        var names = await _dbContext.Secrets.OrderBy(s => s.Id).Select(s => s.Name).ToListAsync();
        await Assert.That(string.Join('|', names)).IsEqualTo("Db|db (2)|Db|a-b");
    }

    // the folder names in the order they were added, separated by '|'
    private async Task<string> FolderNamesAsync() =>
        string.Join('|', await _dbContext.Folders.OrderBy(f => f.Id).Select(f => f.Name).ToListAsync());

    private async Task MigrateAsync()
    {
        await _dbContext.GetService<IMigrator>().MigrateAsync(Migration);
    }

    private async Task ExecuteAsync(string sql)
    {
        await using var command = _connection.CreateCommand();
        command.CommandText = sql;
        await command.ExecuteNonQueryAsync();
    }
}
