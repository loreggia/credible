using System.Security.Cryptography;
using System.Security.Cryptography.X509Certificates;
using Credible.Server.Authentication;
using Microsoft.Extensions.Options;

namespace Credible.Server.Tests.Authentication;

public class CertificateLoaderTest : IDisposable
{
    private const string Name = "Credible:Authentication:SigningCertificate";

    private readonly string _directory = Directory.CreateTempSubdirectory("credible-cert-test").FullName;

    public void Dispose()
    {
        Directory.Delete(_directory, recursive: true);
    }

    [Test]
    public async Task Load_PfxFileWithPassword_HasThePrivateKey()
    {
        using var expected = CreateCertificate();
        var path = Write("cert.pfx", expected.Export(X509ContentType.Pkcs12, "secret"));

        using var certificate = CertificateLoader.Load(
            new CertificateOptions { Path = path, Password = "secret" },
            Name
        );

        await Assert.That(certificate.Thumbprint).IsEqualTo(expected.Thumbprint);
        await Assert.That(certificate.HasPrivateKey).IsTrue();

        // the ephemeral key can be used for what OpenIddict does with it
        using var rsa = certificate.GetRSAPrivateKey()!;
        var data = "data"u8.ToArray();
        var signature = rsa.SignData(data, HashAlgorithmName.SHA256, RSASignaturePadding.Pkcs1);
        await Assert
            .That(rsa.VerifyData(data, signature, HashAlgorithmName.SHA256, RSASignaturePadding.Pkcs1))
            .IsTrue();
        var encrypted = rsa.Encrypt(data, RSAEncryptionPadding.OaepSHA1);
        await Assert.That(rsa.Decrypt(encrypted, RSAEncryptionPadding.OaepSHA1)).IsEquivalentTo(data);
    }

    [Test]
    public async Task Load_PfxFileWithoutPassword()
    {
        using var expected = CreateCertificate();
        var path = Write("cert.pfx", expected.Export(X509ContentType.Pkcs12));

        using var certificate = CertificateLoader.Load(new CertificateOptions { Path = path }, Name);

        await Assert.That(certificate.Thumbprint).IsEqualTo(expected.Thumbprint);
    }

    [Test]
    public async Task Load_WrongPassword_IsInvalid()
    {
        using var expected = CreateCertificate();
        var path = Write("cert.pfx", expected.Export(X509ContentType.Pkcs12, "secret"));

        var exception = Assert.Throws<OptionsValidationException>(() =>
            CertificateLoader.Load(new CertificateOptions { Path = path, Password = "wrong" }, Name)
        );

        await Assert.That(exception.Message).Contains(Name).And.Contains("check the password");
    }

    [Test]
    public async Task Load_MissingFile_IsInvalid()
    {
        var path = Path.Combine(_directory, "missing.pfx");

        var exception = Assert.Throws<OptionsValidationException>(() =>
            CertificateLoader.Load(new CertificateOptions { Path = path }, Name)
        );

        await Assert.That(exception.Message).Contains("doesn't exist");
    }

    [Test]
    public async Task Load_CertificateWithoutPrivateKey_IsInvalid()
    {
        using var withKey = CreateCertificate();
        using var withoutKey = X509CertificateLoader.LoadCertificate(withKey.RawData);
        var path = Write("cert.pfx", withoutKey.Export(X509ContentType.Pkcs12));

        var exception = Assert.Throws<OptionsValidationException>(() =>
            CertificateLoader.Load(new CertificateOptions { Path = path }, Name)
        );

        await Assert.That(exception.Message).Contains("no private key");
    }

    [Test]
    public async Task Load_PathAndThumbprint_IsInvalid()
    {
        var exception = Assert.Throws<OptionsValidationException>(() =>
            CertificateLoader.Load(new CertificateOptions { Path = "cert.pfx", Thumbprint = "AB" }, Name)
        );

        await Assert.That(exception.Message).Contains("not both");
    }

    [Test]
    public async Task Load_UnknownThumbprint_IsInvalid()
    {
        var exception = Assert.Throws<OptionsValidationException>(() =>
            CertificateLoader.Load(
                new CertificateOptions { Thumbprint = "00 11 22 33 44 55 66 77 88 99 AA BB CC DD EE FF 00 11 22 33" },
                Name
            )
        );

        await Assert.That(exception.Message).Contains(Name);
    }

    [Test]
    public async Task IsConfigured()
    {
        await Assert.That(new CertificateOptions().IsConfigured).IsFalse();
        await Assert.That(new CertificateOptions { Path = " " }.IsConfigured).IsFalse();
        await Assert.That(new CertificateOptions { Path = "cert.pfx" }.IsConfigured).IsTrue();
        await Assert.That(new CertificateOptions { Thumbprint = "AB" }.IsConfigured).IsTrue();
    }

    private static X509Certificate2 CreateCertificate()
    {
        using var rsa = RSA.Create(2048);
        var request = new CertificateRequest(
            "CN=Credible Test",
            rsa,
            HashAlgorithmName.SHA256,
            RSASignaturePadding.Pkcs1
        );
        return request.CreateSelfSigned(DateTimeOffset.Now.AddDays(-1), DateTimeOffset.Now.AddDays(1));
    }

    private string Write(string fileName, byte[] content)
    {
        var path = Path.Combine(_directory, fileName);
        File.WriteAllBytes(path, content);
        return path;
    }
}
