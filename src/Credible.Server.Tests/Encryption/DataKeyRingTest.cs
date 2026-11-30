using Credible.Server.Encryption;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;

namespace Credible.Server.Tests.Encryption;

public class DataKeyRingTest : DbContextTest
{
    // e.g. the default values of two secrets
    private static readonly string Purpose = ProtectionPurposes.SecretValue(Guid.NewGuid(), null);
    private static readonly string OtherPurpose = ProtectionPurposes.SecretValue(Guid.NewGuid(), null);

    private const string OtherKey = "HxwdHhscGRgXFhUUExIREA8ODQwLCgkIBwYFBAMCAQA=";

    // the test's own key ring (DbContextTest initializes the one in the services without a key)
    private DataKeyRing Create(EncryptionOptions options) =>
        new(
            new KeyEncryptionKeys(Options.Create(options)),
            ServiceProvider.GetRequiredService<IServiceScopeFactory>(),
            TimeProvider.System,
            NullLogger<DataKeyRing>.Instance
        );

    [Test]
    public async Task WithoutKek_DoesNotEncrypt()
    {
        var ring = Create(new EncryptionOptions());
        await ring.InitializeAsync();

        await Assert.That(ring.Current).IsNull();
        await Assert.That(await DbContext.DataKeys.CountAsync()).IsEqualTo(0);

        var protector = new SecretProtector(ring);
        await Assert.That(protector.IsEnabled).IsFalse();
        await Assert.That(protector.ProtectText("secret", Purpose)).IsEqualTo((null, "secret"));
    }

    [Test]
    public async Task WithKek_GeneratesADataKeyOnce()
    {
        var ring = Create(new EncryptionOptions { Key = TestEncryptionKey });
        await ring.InitializeAsync();
        var current = ring.Current!;

        var again = Create(new EncryptionOptions { Key = TestEncryptionKey });
        await again.InitializeAsync();

        var stored = await DbContext.DataKeys.SingleAsync();
        await Assert.That(stored.Id).IsEqualTo(current.Id);
        await Assert.That(again.Current!.Key).IsEquivalentTo(current.Key);
        await Assert.That(stored.WrappedKey.SequenceEqual(current.Key)).IsFalse();
    }

    [Test]
    public async Task Protect_EncryptsForThePurpose()
    {
        var ring = Create(new EncryptionOptions { Key = TestEncryptionKey });
        await ring.InitializeAsync();
        var protector = new SecretProtector(ring);

        var (keyId, value) = protector.ProtectText("secret", Purpose);

        await Assert.That(keyId).IsEqualTo(ring.Current!.Id);
        await Assert.That(value).DoesNotContain("secret");
        await Assert.That(await protector.UnprotectTextAsync(keyId, value, Purpose)).IsEqualTo("secret");
        await Assert
            .That(async () => await protector.UnprotectTextAsync(keyId, value, OtherPurpose))
            .Throws<System.Security.Cryptography.CryptographicException>();
    }

    [Test]
    public async Task EncryptedDataWithoutKek_RefusesToStart()
    {
        await Create(new EncryptionOptions { Key = TestEncryptionKey }).InitializeAsync();

        await Assert
            .That(() => Create(new EncryptionOptions()).InitializeAsync())
            .Throws<OptionsValidationException>()
            .And.HasMessageContaining("no key-encryption key is configured");
    }

    [Test]
    public async Task AnotherKek_RefusesToStart()
    {
        await Create(new EncryptionOptions { Key = TestEncryptionKey }).InitializeAsync();

        await Assert
            .That(() => Create(new EncryptionOptions { Key = OtherKey }).InitializeAsync())
            .Throws<OptionsValidationException>()
            .And.HasMessageContaining("isn't configured");
    }

    [Test]
    public async Task RotatedKek_WrapsTheDataKeysAgain()
    {
        var old = Create(new EncryptionOptions { Key = TestEncryptionKey });
        await old.InitializeAsync();
        var (keyId, value) = new SecretProtector(old).ProtectText("secret", Purpose);

        // the new key is current, the old one previous
        var rotated = Create(new EncryptionOptions { Key = OtherKey, PreviousKey = TestEncryptionKey });
        await rotated.InitializeAsync();

        var newKekId = SymmetricKeyEncryptionKey.Parse(OtherKey)!.Id;
        await Assert.That((await DbContext.DataKeys.AsNoTracking().SingleAsync()).KekId).IsEqualTo(newKekId);

        // the old key isn't needed anymore, and the values didn't change
        var withoutOld = Create(new EncryptionOptions { Key = OtherKey });
        await withoutOld.InitializeAsync();
        await Assert
            .That(await new SecretProtector(withoutOld).UnprotectTextAsync(keyId, value, Purpose))
            .IsEqualTo("secret");
    }

    [Test]
    public async Task GetAsync_LoadsAKeyAddedByAnotherInstance()
    {
        var first = Create(new EncryptionOptions { Key = TestEncryptionKey });
        await first.InitializeAsync();

        var kek = SymmetricKeyEncryptionKey.Parse(TestEncryptionKey)!;
        var added = new Credible.Server.DataAccess.Entities.DataKeyEntity
        {
            KekId = kek.Id,
            WrappedKey = kek.Wrap(new byte[32]),
            Created = DateTimeOffset.UtcNow,
        };
        DbContext.DataKeys.Add(added);
        await DbContext.SaveChangesAsync();

        var current = first.Current;
        await Assert.That(await first.GetAsync(added.Id)).IsEquivalentTo(new byte[32]);
        await Assert.ThrowsAsync<InvalidOperationException>(() => first.GetAsync(added.Id + 1).AsTask());

        // new values are still encrypted with the key the ring started with
        await Assert.That(first.Current).IsSameReferenceAs(current);
    }

    [Test]
    public async Task GetAsync_AKeyOfAnUnknownKek_FailsOnlyThatRead()
    {
        // e.g. an instance with the old configuration during a rotation
        var ring = Create(new EncryptionOptions { Key = TestEncryptionKey });
        await ring.InitializeAsync();

        var other = SymmetricKeyEncryptionKey.Parse(OtherKey)!;
        var added = new Credible.Server.DataAccess.Entities.DataKeyEntity
        {
            KekId = other.Id,
            WrappedKey = other.Wrap(new byte[32]),
            Created = DateTimeOffset.UtcNow,
        };
        DbContext.DataKeys.Add(added);
        await DbContext.SaveChangesAsync();

        await Assert.ThrowsAsync<InvalidOperationException>(() => ring.GetAsync(added.Id).AsTask());
        await Assert.That(await ring.GetAsync(ring.Current!.Id)).IsEquivalentTo(ring.Current.Key);
    }

    [Test]
    public async Task Protect_BeforeTheRingIsInitialized_Throws()
    {
        var protector = new SecretProtector(Create(new EncryptionOptions { Key = TestEncryptionKey }));

        await Assert.That(protector.IsEnabled).IsTrue();
        await Assert.That(() => protector.ProtectText("secret", Purpose)).Throws<InvalidOperationException>();
    }
}
