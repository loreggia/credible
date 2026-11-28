using Credible.Server.DataAccess.ProviderContexts;
using Credible.Shared.Models.Secrets;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;
using Microsoft.Extensions.Configuration;

namespace Credible.Server.Tests.DataAccess;

/// <summary>
/// The AddFileSecrets migration turns the files attached to secrets into file secrets.
/// </summary>
public class FileSecretMigrationTest : IAsyncDisposable
{
    private const string Before = "20261128000223_AddSecretValues";
    private const string Migration = "20261128131141_AddFileSecrets";

    private readonly SqliteConnection _connection = new("Data Source=:memory:");
    private SqliteDbContext _dbContext = null!;

    [Before(Test)]
    public async Task SetUpAsync()
    {
        await _connection.OpenAsync();
        var options = new DbContextOptionsBuilder<SqliteDbContext>().UseSqlite(_connection).Options;
        _dbContext = new SqliteDbContext(options, new ConfigurationBuilder().Build());

        await _dbContext.GetService<IMigrator>().MigrateAsync(Before);

        // 1: no value, one file; 2: a value and two files, one named like secret 4; 3: no value, two files;
        // 4: a value named readme.txt; 5: a value and a file named like one of secret 2's
        await ExecuteAsync(
            """
            INSERT INTO "Folder" ("Id", "Name", "SortOrder", "Created", "Creator", "Modified", "Modifier", "Uid")
            VALUES (1, 'Apps', 0, 0, 'test', 0, 'test', '00000000-0000-0000-0000-000000000001');
            INSERT INTO "Secret" ("Id", "FolderId", "Name", "Created", "Creator", "Modified", "Modifier", "Uid")
            VALUES (1, 1, 'OnlyFile', 0, 'a', 0, 'a', '00000000-0000-0000-0000-000000000011'),
                   (2, 1, 'WithValue', 0, 'a', 0, 'a', '00000000-0000-0000-0000-000000000012'),
                   (3, 1, 'TwoFiles', 0, 'a', 0, 'a', '00000000-0000-0000-0000-000000000013'),
                   (4, 1, 'Readme.txt', 0, 'a', 0, 'a', '00000000-0000-0000-0000-000000000014'),
                   (5, 1, 'Other', 0, 'a', 0, 'a', '00000000-0000-0000-0000-000000000015');
            INSERT INTO "SecretValue" ("SecretId", "Value", "Created", "Creator", "Modified", "Modifier", "Uid")
            VALUES (2, 'v2', 0, 'a', 0, 'a', '00000000-0000-0000-0000-000000000022'),
                   (4, 'v4', 0, 'a', 0, 'a', '00000000-0000-0000-0000-000000000024'),
                   (5, 'v5', 0, 'a', 0, 'a', '00000000-0000-0000-0000-000000000025');
            INSERT INTO "SecretFile" ("Id", "SecretId", "Name", "ContentType", "Content", "Created", "Creator", "Modified", "Modifier", "Uid")
            VALUES (1, 1, 'a.pfx', 'application/x-pkcs12', X'01', 0, 'a', 0, 'a', '00000000-0000-0000-0000-000000000031'),
                   (2, 2, 'cert.pfx', 'application/x-pkcs12', X'02', 0, 'a', 0, 'a', '00000000-0000-0000-0000-000000000032'),
                   (3, 2, 'readme.txt', 'text/plain', X'03', 0, 'a', 0, 'a', '00000000-0000-0000-0000-000000000033'),
                   (4, 3, 'x.bin', 'application/octet-stream', X'04', 0, 'a', 0, 'a', '00000000-0000-0000-0000-000000000034'),
                   (5, 3, 'y.bin', 'application/octet-stream', X'05', 0, 'a', 0, 'a', '00000000-0000-0000-0000-000000000035'),
                   (6, 5, 'CERT.pfx', 'application/x-pkcs12', X'06', 0, 'a', 0, 'a', '00000000-0000-0000-0000-000000000036');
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
    public async Task SecretWithOnlyOneFile_BecomesAFileSecret()
    {
        // only the columns of this migration: later ones add more to the model
        var secret = await _dbContext
            .Secrets.Where(s => s.Name == "OnlyFile")
            .Select(s => new
            {
                s.Kind,
                Values = s
                    .Values.Select(v => new
                    {
                        v.EnvironmentId,
                        v.FileName,
                        v.ContentType,
                        v.Content,
                    })
                    .ToList(),
            })
            .SingleAsync();

        await Assert.That(secret.Kind).IsEqualTo(SecretKind.File);
        var value = secret.Values.Single();
        await Assert.That(value.EnvironmentId).IsNull();
        await Assert.That(value.FileName).IsEqualTo("a.pfx");
        await Assert.That(value.ContentType).IsEqualTo("application/x-pkcs12");
        await Assert.That(value.Content).IsEquivalentTo(new byte[] { 1 });
    }

    [Test]
    public async Task OtherFiles_BecomeFileSecretsNamedAfterTheFile_OrWithTheSecretOnAClash()
    {
        var fileSecrets = await _dbContext
            .Secrets.Where(s => s.Kind == SecretKind.File && s.Name != "OnlyFile")
            .Select(s => new
            {
                s.Name,
                s.FolderId,
                s.Uid,
                File = s.Values.Single().FileName,
                Content = s.Values.Single().Content,
            })
            .ToListAsync();

        await Assert
            .That(fileSecrets.Select(s => s.Name).Order())
            .IsEquivalentTo(["CERT.pfx (Other)", "cert.pfx", "readme.txt (WithValue)", "x.bin", "y.bin"]);
        await Assert.That(fileSecrets).All().Satisfy(s => s.FolderId, x => x.IsEqualTo(1L));

        // they keep the files' uids, so links to the files keep working
        var cert = fileSecrets.Single(s => s.Name == "cert.pfx");
        await Assert.That(cert.Uid).IsEqualTo(Guid.Parse("00000000-0000-0000-0000-000000000032"));
        await Assert.That(cert.Content).IsEquivalentTo(new byte[] { 2 });
        await Assert.That(fileSecrets.Single(s => s.Name == "CERT.pfx (Other)").File).IsEqualTo("CERT.pfx");
    }

    [Test]
    public async Task SecretsThatHadFiles_KeepTheirValues()
    {
        var secrets = await _dbContext
            .Secrets.Where(s => s.Kind == SecretKind.Value)
            .OrderBy(s => s.Id)
            .Select(s => new { s.Name, Values = s.Values.Select(v => v.Value ?? "").ToList() })
            .ToListAsync();

        await Assert.That(secrets.Select(s => s.Name)).IsEquivalentTo(["WithValue", "TwoFiles", "Readme.txt", "Other"]);
        await Assert.That(secrets.Single(s => s.Name == "WithValue").Values).IsEquivalentTo(["v2"]);
        await Assert.That(secrets.Single(s => s.Name == "TwoFiles").Values).IsEmpty();
    }

    [Test]
    public async Task Down_TurnsTheDefaultFilesBackIntoFilesOfTheirSecrets()
    {
        await _dbContext.GetService<IMigrator>().MigrateAsync(Before);

        var files = await _dbContext
            .Database.SqlQueryRaw<string>(
                """SELECT s."Name" || '/' || f."Name" AS "Value" FROM "SecretFile" AS f JOIN "Secret" AS s ON s."Id" = f."SecretId" """
            )
            .ToListAsync();

        await Assert.That(files).Contains("OnlyFile/a.pfx").And.Contains("cert.pfx/cert.pfx");
        await Assert.That(files).Count().IsEqualTo(6);
    }

    private async Task ExecuteAsync(string sql)
    {
        await using var command = _connection.CreateCommand();
        command.CommandText = sql;
        await command.ExecuteNonQueryAsync();
    }
}
