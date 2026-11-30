using System.Text;
using Credible.Server.Features.Secrets;
using Credible.Shared.Models.Permissions;
using Credible.Shared.Models.Secrets;
using Microsoft.EntityFrameworkCore;

namespace Credible.Server.Tests.Features.Secrets;

/// <summary>
/// The secrets with a key-encryption key configured: the values, files and versions are stored encrypted and read as
/// they were set.
/// </summary>
public class EncryptedSecretsTest : FeatureTest
{
    protected override string? EncryptionKey => TestEncryptionKey;

    protected override IEnumerable<AreaPermission> DefaultAreaPermissions =>
        [new(PermissionArea.Folders, PermissionLevel.Write)];

    private T Get<T>()
        where T : notnull => ServiceProvider.GetRequiredService<T>();

    [Test]
    public async Task ValueSecret_IsStoredEncrypted_AndReadAsSet()
    {
        var folder = await ServiceProvider.CreateFolderAsync("Apps");
        var created = await Get<CreateSecret.Handler>()
            .HandleAsync(new CreateSecretRequest(folder.Uid, "Db", "p@ssw0rd"));

        DbContext.ChangeTracker.Clear();
        var value = await DbContext.SecretValues.SingleAsync();
        var version = await DbContext.SecretValueVersions.SingleAsync();
        foreach (var stored in new[] { value.Value, version.Value })
        {
            await Assert.That(stored).IsNotNull().And.DoesNotContain("p@ssw0rd");
        }

        await Assert.That(value.KeyId).IsNotNull();
        await Assert.That(version.KeyId).IsEqualTo(value.KeyId);

        var read = await Get<GetSecretValue.Handler>().HandleAsync(new GetSecretValueRequest("Apps/Db"));
        await Assert.That(read.Value).IsEqualTo("p@ssw0rd");

        var secret = await Get<GetSecret.Handler>().HandleAsync(new GetSecretRequest(created.Uid));
        await Assert.That(secret.Value).IsEqualTo("p@ssw0rd");
    }

    [Test]
    public async Task Update_WithTheSameValue_IsNoNewVersion()
    {
        var folder = await ServiceProvider.CreateFolderAsync("Apps");
        var created = await Get<CreateSecret.Handler>().HandleAsync(new CreateSecretRequest(folder.Uid, "Db", "one"));

        // the stored value is encrypted with a new nonce each time, so it's compared decrypted
        await Get<UpdateSecret.Handler>().HandleAsync(new UpdateSecretRequest(created.Uid, "Db", "one"));
        await Assert.That(await DbContext.SecretValueVersions.CountAsync()).IsEqualTo(1);

        await Get<UpdateSecret.Handler>().HandleAsync(new UpdateSecretRequest(created.Uid, "Db", "two"));
        await Assert.That(await DbContext.SecretValueVersions.CountAsync()).IsEqualTo(2);

        var first = await Get<GetSecretVersion.Handler>()
            .HandleAsync(new GetSecretVersionRequest(created.Uid, 1, null));
        await Assert.That(first.Value).IsEqualTo("one");
    }

    [Test]
    public async Task RestoreVersion_RestoresTheValue()
    {
        var folder = await ServiceProvider.CreateFolderAsync("Apps");
        var created = await Get<CreateSecret.Handler>().HandleAsync(new CreateSecretRequest(folder.Uid, "Db", "one"));
        await Get<UpdateSecret.Handler>().HandleAsync(new UpdateSecretRequest(created.Uid, "Db", "two"));

        await Get<RestoreSecretVersion.Handler>().HandleAsync(new RestoreSecretVersionRequest(created.Uid, 1, null));

        var read = await Get<GetSecretValue.Handler>().HandleAsync(new GetSecretValueRequest("Apps/Db"));
        await Assert.That(read.Value).IsEqualTo("one");
        await Assert.That(read.Version).IsEqualTo(3);
    }

    [Test]
    public async Task FileSecret_IsStoredEncrypted_WithItsSize()
    {
        var folder = await ServiceProvider.CreateFolderAsync("Apps");
        var created = await Get<CreateSecret.Handler>()
            .HandleAsync(
                new CreateSecretRequest(folder.Uid, "Cert", null, null, SecretKind.File)
                {
                    Files = Utils.CreateFiles((SecretFileParts.Default, "cert.pem", "-----BEGIN")),
                }
            );

        DbContext.ChangeTracker.Clear();
        var value = await DbContext.SecretValues.SingleAsync();
        await Assert.That(value.KeyId).IsNotNull();
        await Assert.That(value.Size).IsEqualTo(10);
        await Assert.That(Encoding.UTF8.GetString(value.Content!)).DoesNotContain("BEGIN");

        // the sizes are those of the file, not of the encrypted content
        var secret = await Get<GetSecret.Handler>().HandleAsync(new GetSecretRequest(created.Uid));
        await Assert.That(secret.File!.Size).IsEqualTo(10);
        var list = await Get<SecretList.Handler>().HandleAsync(new SecretListRequest(folder.Uid));
        await Assert.That(list.Items.Single().File!.Size).IsEqualTo(10);
        var versions = await Get<SecretVersionList.Handler>().HandleAsync(new SecretVersionListRequest(created.Uid));
        await Assert.That(versions.Items.Single().File!.Size).IsEqualTo(10);
        var version = await Get<GetSecretVersion.Handler>()
            .HandleAsync(new GetSecretVersionRequest(created.Uid, 1, null));
        await Assert.That(version.File!.Size).IsEqualTo(10);

        await Assert.That(await DownloadAsync(created.Uid, null)).IsEqualTo("-----BEGIN");
        await Assert.That(await DownloadAsync(created.Uid, 1)).IsEqualTo("-----BEGIN");
    }

    [Test]
    public async Task PlaintextRows_AreStillRead()
    {
        // e.g. written before encryption was configured, and not encrypted yet
        var folder = await ServiceProvider.CreateFolderAsync("Apps");
        await ServiceProvider.CreateSecretAsync(folder.Uid, "Db");
        await DbContext.SecretValues.ExecuteUpdateAsync(s =>
            s.SetProperty(v => v.KeyId, (long?)null).SetProperty(v => v.Value, "plain")
        );

        var read = await Get<GetSecretValue.Handler>().HandleAsync(new GetSecretValueRequest("Apps/Db"));
        await Assert.That(read.Value).IsEqualTo("plain");
    }

    [Test]
    public async Task AValueCopiedFromAnotherSecret_FailsToDecrypt()
    {
        // e.g. by someone who can write to the database, into a secret they may read
        var folder = await ServiceProvider.CreateFolderAsync("Apps");
        await ServiceProvider.CreateSecretAsync(folder.Uid, "Prod");
        await ServiceProvider.CreateSecretAsync(folder.Uid, "Mine");
        var prod = await DbContext.SecretValues.AsNoTracking().SingleAsync(v => v.Secret.Name == "Prod");
        await DbContext
            .SecretValues.Where(v => v.Secret.Name == "Mine")
            .ExecuteUpdateAsync(s => s.SetProperty(v => v.Value, prod.Value).SetProperty(v => v.KeyId, prod.KeyId));

        await Assert.ThrowsAsync<System.Security.Cryptography.CryptographicException>(() =>
            Get<GetSecretValue.Handler>().HandleAsync(new GetSecretValueRequest("Apps/Mine"))
        );
    }

    [Test]
    public async Task AFileCopiedFromAnotherSecret_FailsToDecrypt()
    {
        var folder = await ServiceProvider.CreateFolderAsync("Apps");
        await ServiceProvider.CreateSecretAsync(folder.Uid, "Prod", withFile: true);
        var mine = await ServiceProvider.CreateSecretAsync(folder.Uid, "Mine", withFile: true);
        var prod = await DbContext.SecretValues.AsNoTracking().SingleAsync(v => v.Secret.Name == "Prod");
        await DbContext
            .SecretValues.Where(v => v.Secret.Name == "Mine")
            .ExecuteUpdateAsync(s => s.SetProperty(v => v.Content, prod.Content).SetProperty(v => v.KeyId, prod.KeyId));

        await Assert.ThrowsAsync<System.Security.Cryptography.CryptographicException>(() => DownloadAsync(mine, null));
    }

    private async Task<string> DownloadAsync(Guid uid, int? version)
    {
        var file = await Get<GetSecretFile.Handler>().HandleAsync(new GetSecretFileRequest(uid, null, version));
        using var reader = new StreamReader(file.Stream);
        return await reader.ReadToEndAsync();
    }
}
