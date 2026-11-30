using System.Text;
using Credible.Server.DataAccess.Entities;
using Credible.Server.Encryption;
using Credible.Server.Features.Secrets;
using Credible.Server.Tests.Features;
using Credible.Server.Tests.Features.Secrets;
using Credible.Shared.Models.Permissions;
using Credible.Shared.Models.Secrets;
using Microsoft.AspNetCore.DataProtection.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore;

namespace Credible.Server.Tests.Encryption;

public class ExistingDataEncryptorTest : FeatureTest
{
    protected override string? EncryptionKey => TestEncryptionKey;

    protected override IEnumerable<AreaPermission> DefaultAreaPermissions =>
        [new(PermissionArea.Folders, PermissionLevel.Write)];

    private ExistingDataEncryptor Encryptor => ServiceProvider.GetRequiredService<ExistingDataEncryptor>();

    private ISecretProtector Protector => ServiceProvider.GetRequiredService<ISecretProtector>();

    [Test]
    public async Task Encrypt_EncryptsThePlaintextRows()
    {
        var folder = await ServiceProvider.CreateFolderAsync("Apps");
        await ServiceProvider.CreateSecretAsync(folder.Uid, "Db");
        await ServiceProvider.CreateSecretAsync(folder.Uid, "Cert", withFile: true);
        await MakePlaintextAsync();

        DbContext.Settings.Add(new SettingEntity { Key = "Credible:Email:SendGrid:ApiKey", SensitiveValue = "SG.key" });
        DbContext.TokenCertificates.Add(
            new TokenCertificateEntity
            {
                Data = [1, 2, 3],
                Generation = 1,
                NotBefore = DateTimeOffset.UtcNow,
                NotAfter = DateTimeOffset.UtcNow.AddDays(1),
            }
        );
        await DbContext.SaveChangesAsync();

        // 2 values, 2 versions, the setting and the certificate
        await Assert.That(await Encryptor.EncryptAsync()).IsEqualTo(6);
        await Assert.That(await Encryptor.EncryptAsync()).IsEqualTo(0);

        DbContext.ChangeTracker.Clear();
        var values = await DbContext.SecretValues.Include(v => v.Secret).ToListAsync();
        var versions = await DbContext.SecretValueVersions.Include(v => v.Secret).ToListAsync();
        foreach (var row in values.Cast<ISecretValueData>().Concat(versions))
        {
            await Assert.That(row.KeyId).IsNotNull();
        }

        var text = values.Single(v => v.Secret.Name == "Db");
        await Assert.That(text.Value).IsNotEqualTo("Value");
        await Assert
            .That(
                await Protector.UnprotectTextAsync(
                    text.KeyId,
                    text.Value,
                    ProtectionPurposes.SecretValue(text.Secret.Uid, null)
                )
            )
            .IsEqualTo("Value");

        var file = values.Single(v => v.Secret.Name == "Cert");
        await Assert.That(file.Size).IsEqualTo(4);
        await Assert
            .That(
                Encoding.UTF8.GetString(
                    await Protector.UnprotectAsync(
                        file.KeyId,
                        file.Content!,
                        ProtectionPurposes.SecretFile(file.Secret.Uid, null)
                    )
                )
            )
            .IsEqualTo("Test");

        var setting = await DbContext.Settings.SingleAsync();
        await Assert.That(setting.SensitiveValue).IsNotEqualTo("SG.key");
        await Assert
            .That(
                await Protector.UnprotectTextAsync(
                    setting.KeyId,
                    setting.SensitiveValue,
                    ProtectionPurposes.Setting(setting.Key)
                )
            )
            .IsEqualTo("SG.key");

        var certificate = await DbContext.TokenCertificates.SingleAsync();
        await Assert
            .That(
                await Protector.UnprotectAsync(certificate.KeyId, certificate.Data, ProtectionPurposes.TokenCertificate)
            )
            .IsEquivalentTo(new byte[] { 1, 2, 3 });

        // and the handlers read them
        var read = await ServiceProvider
            .GetRequiredService<GetSecretValue.Handler>()
            .HandleAsync(new GetSecretValueRequest("Apps/Db"));
        await Assert.That(read.Value).IsEqualTo("Value");
    }

    [Test]
    public async Task Encrypt_LeavesTheEncryptedRows()
    {
        var folder = await ServiceProvider.CreateFolderAsync("Apps");
        await ServiceProvider.CreateSecretAsync(folder.Uid, "Db");
        var before = await DbContext.SecretValues.AsNoTracking().Select(v => v.Value).SingleAsync();

        await Assert.That(await Encryptor.EncryptAsync()).IsEqualTo(0);

        var after = await DbContext.SecretValues.AsNoTracking().Select(v => v.Value).SingleAsync();
        await Assert.That(after).IsEqualTo(before);
    }

    [Test]
    public async Task Encrypt_DeletesTheUnencryptedDataProtectionKeys()
    {
        DbContext.DataProtectionKeys.AddRange(
            new DataProtectionKey { FriendlyName = "plain", Xml = "<key><descriptor><masterKey /></descriptor></key>" },
            new DataProtectionKey
            {
                FriendlyName = "encrypted",
                Xml = "<key><descriptor><encryptedSecret /></descriptor></key>",
            }
        );
        await DbContext.SaveChangesAsync();

        await Encryptor.EncryptAsync();

        var names = await DbContext.DataProtectionKeys.Select(k => k.FriendlyName!).ToListAsync();
        await Assert.That(names).IsEquivalentTo(["encrypted"]);
    }

    [Test]
    public async Task Encrypt_WithoutKek_DoesNothing()
    {
        DbContext.DataProtectionKeys.Add(new DataProtectionKey { FriendlyName = "plain", Xml = "<key />" });
        await DbContext.SaveChangesAsync();

        var keks = new KeyEncryptionKeys(Microsoft.Extensions.Options.Options.Create(new EncryptionOptions()));
        var encryptor = new ExistingDataEncryptor(
            DbContext,
            new SecretProtector(
                new DataKeyRing(
                    keks,
                    ServiceProvider.GetRequiredService<IServiceScopeFactory>(),
                    TimeProvider.System,
                    Microsoft.Extensions.Logging.Abstractions.NullLogger<DataKeyRing>.Instance
                )
            ),
            keks,
            Microsoft.Extensions.Logging.Abstractions.NullLogger<ExistingDataEncryptor>.Instance
        );

        await Assert.That(await encryptor.EncryptAsync()).IsEqualTo(0);
        await Assert.That(await DbContext.DataProtectionKeys.CountAsync()).IsEqualTo(1);
    }

    [Test]
    public async Task Encrypt_InBatches()
    {
        var folder = await ServiceProvider.CreateFolderAsync("Apps");
        for (var i = 0; i < ExistingDataEncryptor.BatchSize + 5; i++)
        {
            await ServiceProvider.CreateSecretAsync(folder.Uid, $"S{i}");
        }

        await MakePlaintextAsync();

        await Assert.That(await Encryptor.EncryptAsync()).IsEqualTo(2 * (ExistingDataEncryptor.BatchSize + 5));
        await Assert.That(await DbContext.SecretValues.CountAsync(v => v.KeyId == null)).IsEqualTo(0);
    }

    /// <summary>
    /// Turns the secret values and versions into rows written before encryption was configured.
    /// </summary>
    private async Task MakePlaintextAsync()
    {
        // the test secrets only have default values
        var rows = await DbContext.SecretValues.AsNoTracking().Include(v => v.Secret).ToListAsync();
        foreach (var row in rows)
        {
            var value = await Protector.UnprotectTextAsync(
                row.KeyId,
                row.Value,
                ProtectionPurposes.SecretValue(row.Secret.Uid, null)
            );
            var content = await Protector.UnprotectNullableAsync(
                row.KeyId,
                row.Content,
                ProtectionPurposes.SecretFile(row.Secret.Uid, null)
            );
            await DbContext
                .SecretValues.Where(v => v.Id == row.Id)
                .ExecuteUpdateAsync(s =>
                    s.SetProperty(v => v.KeyId, (long?)null)
                        .SetProperty(v => v.Value, value)
                        .SetProperty(v => v.Content, content)
                );
            await DbContext
                .SecretValueVersions.Where(v => v.SecretId == row.SecretId)
                .ExecuteUpdateAsync(s =>
                    s.SetProperty(v => v.KeyId, (long?)null)
                        .SetProperty(v => v.Value, value)
                        .SetProperty(v => v.Content, content)
                );
        }

        DbContext.ChangeTracker.Clear();
    }
}
