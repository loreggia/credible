using System.Xml.Linq;
using Credible.Server.DataAccess;
using Credible.Server.Encryption;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.AspNetCore.DataProtection.KeyManagement;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;

namespace Credible.Server.Tests.Encryption;

/// <summary>
/// The ASP.NET Core data protection key ring, set up as in the server, with a KEK.
/// </summary>
public class DataProtectionEncryptionTest : DbContextTest
{
    protected override string? EncryptionKey => TestEncryptionKey;

    protected override void ConfigureServices(IServiceCollection services, IConfigurationRoot config)
    {
        // as in Program.cs: data protection first, then the encryption that configures its XML encryptor
        services.AddDataProtection().SetApplicationName("Credible").PersistKeysToDbContext<ApplicationDbContext>();
        base.ConfigureServices(services, config);
    }

    [Test]
    public async Task StoredKeys_AreEncryptedWithTheKek()
    {
        var protector = ServiceProvider.GetRequiredService<IDataProtectionProvider>().CreateProtector("test");
        var payload = protector.Protect("cookie");

        var xml = (await DbContext.DataProtectionKeys.AsNoTracking().SingleAsync()).Xml!;
        await Assert.That(xml).Contains("encryptedSecret").And.Contains("credibleEncryptedKey");
        await Assert.That(xml).DoesNotContain("<value>");

        // the stored key decrypts with the KEK
        var encrypted = XElement.Parse(xml).Descendants().Single(e => e.Name.LocalName == "credibleEncryptedKey");
        var decrypted = new KeyRingXmlDecryptor(ServiceProvider).Decrypt(encrypted);
        await Assert.That(decrypted.Name.LocalName).IsEqualTo("masterKey");

        // and survives the startup step
        await ServiceProvider.GetRequiredService<ExistingDataEncryptor>().EncryptAsync();
        await Assert.That(await DbContext.DataProtectionKeys.CountAsync()).IsEqualTo(1);
        await Assert.That(protector.Unprotect(payload)).IsEqualTo("cookie");
    }

    [Test]
    public async Task Revocations_AreKept()
    {
        var keyManager = ServiceProvider.GetRequiredService<IKeyManager>();
        keyManager.CreateNewKey(DateTimeOffset.UtcNow, DateTimeOffset.UtcNow.AddDays(90));
        keyManager.RevokeAllKeys(DateTimeOffset.UtcNow, "leaked");
        var before = await DbContext.DataProtectionKeys.AsNoTracking().Select(k => k.Xml).ToListAsync();

        await ServiceProvider.GetRequiredService<ExistingDataEncryptor>().EncryptAsync();

        var after = await DbContext.DataProtectionKeys.AsNoTracking().Select(k => k.Xml).ToListAsync();
        await Assert.That(after).IsEquivalentTo(before);
        await Assert.That(after.Any(x => x!.StartsWith("<revocation"))).IsTrue();
    }

    [Test]
    public async Task UnencryptedKeys_AreDeleted_ButNotTheRevocations()
    {
        DbContext.DataProtectionKeys.AddRange(
            new()
            {
                FriendlyName = "plain",
                Xml = "<key id=\"1\"><descriptor><masterKey><value>x</value></masterKey></descriptor></key>",
            },
            new() { FriendlyName = "revocation", Xml = "<revocation version=\"1\"><key id=\"*\" /></revocation>" }
        );
        await DbContext.SaveChangesAsync();

        await ServiceProvider.GetRequiredService<ExistingDataEncryptor>().EncryptAsync();

        var names = await DbContext.DataProtectionKeys.Select(k => k.FriendlyName!).ToListAsync();
        await Assert.That(names).IsEquivalentTo(["revocation"]);
    }
}
