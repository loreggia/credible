using Credible.Server.DataAccess.ProviderContexts;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;
using Microsoft.Extensions.Configuration;

namespace Credible.Server.Tests.DataAccess;

/// <summary>
/// The AddSecretValues migration moves each secret's value into a default value, and back when it's reverted.
/// </summary>
public class SecretValueMigrationTest : IAsyncDisposable
{
    private const string Before = "20261127233136_AddEnvironments";
    private const string Migration = "20261128000223_AddSecretValues";

    private readonly SqliteConnection _connection = new("Data Source=:memory:");
    private SqliteDbContext _dbContext = null!;

    [Before(Test)]
    public async Task SetUpAsync()
    {
        await _connection.OpenAsync();
        var options = new DbContextOptionsBuilder<SqliteDbContext>().UseSqlite(_connection).Options;
        _dbContext = new SqliteDbContext(options, new ConfigurationBuilder().Build());

        await _dbContext.GetService<IMigrator>().MigrateAsync(Before);

        await ExecuteAsync(
            """
            INSERT INTO "Folder" ("Id", "Name", "SortOrder", "Created", "Creator", "Modified", "Modifier", "Uid")
            VALUES (1, 'Apps', 0, 0, 'test', 0, 'test', '00000000-0000-0000-0000-000000000001');
            INSERT INTO "Secret" ("Id", "FolderId", "Name", "Value", "Created", "Creator", "Modified", "Modifier", "Uid")
            VALUES (1, 1, 'WithValue', 'secret value', 0, 'alice', 0, 'bob', '00000000-0000-0000-0000-000000000011'),
                   (2, 1, 'WithoutValue', NULL, 0, 'alice', 0, 'bob', '00000000-0000-0000-0000-000000000012'),
                   (3, 1, 'Empty', '', 0, 'alice', 0, 'bob', '00000000-0000-0000-0000-000000000013');
            """
        );
    }

    public async ValueTask DisposeAsync()
    {
        await _dbContext.DisposeAsync();
        await _connection.DisposeAsync();
        GC.SuppressFinalize(this);
    }

    [Test]
    public async Task Up_MovesValuesIntoDefaultValues()
    {
        await _dbContext.GetService<IMigrator>().MigrateAsync(Migration);

        var values = await _dbContext
            .SecretValues.OrderBy(v => v.SecretId)
            .Select(v => new
            {
                v.SecretId,
                v.EnvironmentId,
                v.Value,
                v.Creator,
                v.Modifier,
                v.Uid,
            })
            .ToListAsync();

        await Assert.That(values.Select(v => v.SecretId)).IsEquivalentTo([1L, 3L]);
        await Assert.That(values.Select(v => v.Value ?? "<null>")).IsEquivalentTo(["secret value", ""]);
        await Assert.That(values).All().Satisfy(v => v.EnvironmentId, x => x.IsNull());
        await Assert.That(values[0].Creator).IsEqualTo("alice");
        await Assert.That(values[0].Modifier).IsEqualTo("bob");
        await Assert.That(values[0].Uid).IsNotEqualTo(values[1].Uid);
        await Assert.That(values[0].Uid).IsNotEqualTo(Guid.Empty);
    }

    [Test]
    public async Task Down_MovesDefaultValuesBack()
    {
        await _dbContext.GetService<IMigrator>().MigrateAsync(Migration);
        await _dbContext.GetService<IMigrator>().MigrateAsync(Before);

        var values = await _dbContext
            .Database.SqlQueryRaw<string?>("""SELECT "Value" AS "Value" FROM "Secret" ORDER BY "Id" """)
            .ToListAsync();

        await Assert.That(values.Select(v => v ?? "<null>")).IsEquivalentTo(["secret value", "<null>", ""]);
    }

    private async Task ExecuteAsync(string sql)
    {
        await using var command = _connection.CreateCommand();
        command.CommandText = sql;
        await command.ExecuteNonQueryAsync();
    }
}
