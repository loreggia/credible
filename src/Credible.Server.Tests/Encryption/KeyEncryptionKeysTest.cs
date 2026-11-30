using System.Security.Cryptography;
using System.Security.Cryptography.X509Certificates;
using Credible.Server.Authentication;
using Credible.Server.Encryption;
using Microsoft.Extensions.Options;

namespace Credible.Server.Tests.Encryption;

public class KeyEncryptionKeysTest
{
    private const string Key = "AAECAwQFBgcICQoLDA0ODxAREhMUFRYXGBkaGxwdHh8=";
    private const string OtherKey = "HxwdHhscGRgXFhUUExIREA8ODQwLCgkIBwYFBAMCAQA=";

    [Test]
    public async Task NothingConfigured_HasNoCurrentKey()
    {
        var keks = Create(new EncryptionOptions());

        await Assert.That(keks.Current).IsNull();
        await Assert.That(keks.Previous).IsNull();
    }

    [Test]
    public async Task Key_WrapsAndUnwraps()
    {
        var keks = Create(new EncryptionOptions { Key = Key });
        var dataKey = RandomNumberGenerator.GetBytes(32);

        var wrapped = keks.Current!.Wrap(dataKey);

        await Assert.That(wrapped.SequenceEqual(dataKey)).IsFalse();
        await Assert.That(keks.Current.Unwrap(wrapped)).IsEquivalentTo(dataKey);
        await Assert.That(keks.Current.Id).StartsWith("key:");
        await Assert.That(keks.Current.Id).DoesNotContain(Key);
    }

    [Test]
    public async Task Key_IdDependsOnTheKey()
    {
        var first = Create(new EncryptionOptions { Key = Key }).Current!;
        var again = Create(new EncryptionOptions { Key = Key }).Current!;
        var other = Create(new EncryptionOptions { Key = OtherKey }).Current!;

        await Assert.That(again.Id).IsEqualTo(first.Id);
        await Assert.That(other.Id).IsNotEqualTo(first.Id);
        await Assert.That(() => other.Unwrap(first.Wrap(new byte[32]))).Throws<CryptographicException>();
    }

    [Test]
    [Arguments("not base64")]
    [Arguments("AAECAwQFBgcICQoLDA0ODxAREhMUFRYXGBkaGxw=")]
    public async Task InvalidKey_IsRefused(string key)
    {
        await Assert
            .That(() => Create(new EncryptionOptions { Key = key }))
            .Throws<OptionsValidationException>()
            .And.HasMessageContaining("Credible:Encryption:Key");
    }

    [Test]
    public async Task CertificateAndKey_AreRefused()
    {
        var options = new EncryptionOptions
        {
            Key = Key,
            Certificate = new CertificateOptions { Thumbprint = "00" },
        };

        await Assert
            .That(() => Create(options))
            .Throws<OptionsValidationException>()
            .And.HasMessageContaining("not both");
    }

    [Test]
    public async Task PreviousKeyWithoutACurrentOne_IsRefused()
    {
        await Assert
            .That(() => Create(new EncryptionOptions { PreviousKey = Key }))
            .Throws<OptionsValidationException>();
    }

    [Test]
    public async Task PreviousKeyAndCertificate_AreRefused()
    {
        var options = new EncryptionOptions
        {
            Key = Key,
            PreviousKey = OtherKey,
            PreviousCertificate = new CertificateOptions { Thumbprint = "00" },
        };

        await Assert
            .That(() => Create(options))
            .Throws<OptionsValidationException>()
            .And.HasMessageContaining("not both");
    }

    [Test]
    public async Task PreviousKeyThatIsTheCurrentOne_IsRefused()
    {
        await Assert
            .That(() => Create(new EncryptionOptions { Key = Key, PreviousKey = Key }))
            .Throws<OptionsValidationException>()
            .And.HasMessageContaining("is the current one");
    }

    [Test]
    public async Task Find_FindsTheCurrentAndThePreviousKey()
    {
        var keks = Create(new EncryptionOptions { Key = Key, PreviousKey = OtherKey });
        var previous = Create(new EncryptionOptions { Key = OtherKey }).Current!;

        await Assert.That(keks.Find(keks.Current!.Id)).IsSameReferenceAs(keks.Current);
        await Assert.That(keks.Find(previous.Id)!.Id).IsEqualTo(previous.Id);
        await Assert.That(keks.PreviousSetting).IsEqualTo("Credible:Encryption:PreviousKey");
        await Assert.That(keks.Find("key:unknown")).IsNull();
    }

    [Test]
    public async Task Certificate_WrapsAndUnwraps()
    {
        using var certificate = CreateCertificate();
        var kek = new CertificateKeyEncryptionKey(certificate);
        var dataKey = RandomNumberGenerator.GetBytes(32);

        await Assert.That(kek.Unwrap(kek.Wrap(dataKey))).IsEquivalentTo(dataKey);
        await Assert.That(kek.Id).IsEqualTo("certificate:" + certificate.GetCertHashString(HashAlgorithmName.SHA256));
    }

    [Test]
    public async Task CertificateFile_IsLoaded()
    {
        using var certificate = CreateCertificate();
        var path = Path.GetTempFileName();
        try
        {
            await File.WriteAllBytesAsync(path, certificate.Export(X509ContentType.Pkcs12, "pw"));
            var keks = Create(
                new EncryptionOptions
                {
                    Certificate = new CertificateOptions { Path = path, Password = "pw" },
                }
            );

            await Assert
                .That(keks.Current!.Id)
                .IsEqualTo("certificate:" + certificate.GetCertHashString(HashAlgorithmName.SHA256));
        }
        finally
        {
            File.Delete(path);
        }
    }

    [Test]
    public async Task CertificateWithoutRsaKey_IsRefused()
    {
        using var ecdsa = ECDsa.Create();
        using var certificate = new CertificateRequest("CN=Test", ecdsa, HashAlgorithmName.SHA256).CreateSelfSigned(
            DateTimeOffset.UtcNow,
            DateTimeOffset.UtcNow.AddDays(1)
        );
        var path = Path.GetTempFileName();
        try
        {
            await File.WriteAllBytesAsync(path, certificate.Export(X509ContentType.Pkcs12));

            await Assert
                .That(() => Create(new EncryptionOptions { Certificate = new CertificateOptions { Path = path } }))
                .Throws<OptionsValidationException>()
                .And.HasMessageContaining("RSA");
        }
        finally
        {
            File.Delete(path);
        }
    }

    [Test]
    public async Task CertificateWithASmallRsaKey_IsRefused()
    {
        using var rsa = RSA.Create(1024);
        using var certificate = new CertificateRequest(
            "CN=Test",
            rsa,
            HashAlgorithmName.SHA256,
            RSASignaturePadding.Pkcs1
        ).CreateSelfSigned(DateTimeOffset.UtcNow, DateTimeOffset.UtcNow.AddDays(1));

        await Assert.That(CertificateKeyEncryptionKey.Check(certificate)).Contains("at least 2048 bits");
        await Assert.That(() => new CertificateKeyEncryptionKey(certificate)).Throws<ArgumentException>();
    }

    private static KeyEncryptionKeys Create(EncryptionOptions options) => new(Options.Create(options));

    private static X509Certificate2 CreateCertificate()
    {
        using var rsa = RSA.Create(2048);
        return new CertificateRequest(
            "CN=Test",
            rsa,
            HashAlgorithmName.SHA256,
            RSASignaturePadding.Pkcs1
        ).CreateSelfSigned(DateTimeOffset.UtcNow, DateTimeOffset.UtcNow.AddDays(1));
    }
}
