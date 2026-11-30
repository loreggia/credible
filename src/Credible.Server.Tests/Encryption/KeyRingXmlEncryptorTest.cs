using System.Security.Cryptography;
using System.Xml.Linq;
using Credible.Server.Encryption;
using Microsoft.Extensions.Options;

namespace Credible.Server.Tests.Encryption;

public class KeyRingXmlEncryptorTest
{
    private const string Key = "AAECAwQFBgcICQoLDA0ODxAREhMUFRYXGBkaGxwdHh8=";
    private const string OtherKey = "HxwdHhscGRgXFhUUExIREA8ODQwLCgkIBwYFBAMCAQA=";

    private static readonly XElement Plaintext = new("key", new XElement("secret", "master-key-material"));

    [Test]
    public async Task Decrypt_ReturnsTheEncryptedElement()
    {
        var keks = Create(new EncryptionOptions { Key = Key });

        var encrypted = new KeyRingXmlEncryptor(keks.Current!).Encrypt(Plaintext);

        await Assert.That(encrypted.DecryptorType).IsEqualTo(typeof(KeyRingXmlDecryptor));
        await Assert.That(encrypted.EncryptedElement.ToString()).DoesNotContain("master-key-material");
        var decrypted = Decryptor(keks).Decrypt(encrypted.EncryptedElement);
        await Assert.That(XNode.DeepEquals(decrypted, Plaintext)).IsTrue();
    }

    [Test]
    public async Task Decrypt_WithAPreviousKek()
    {
        var encrypted = new KeyRingXmlEncryptor(Create(new EncryptionOptions { Key = Key }).Current!).Encrypt(
            Plaintext
        );

        var rotated = Create(new EncryptionOptions { Key = OtherKey, PreviousKey = Key });

        var decrypted = Decryptor(rotated).Decrypt(encrypted.EncryptedElement);
        await Assert.That(XNode.DeepEquals(decrypted, Plaintext)).IsTrue();
    }

    [Test]
    public async Task Decrypt_WithoutTheKek_Throws()
    {
        var encrypted = new KeyRingXmlEncryptor(Create(new EncryptionOptions { Key = Key }).Current!).Encrypt(
            Plaintext
        );

        var other = Create(new EncryptionOptions { Key = OtherKey });

        await Assert.That(() => Decryptor(other).Decrypt(encrypted.EncryptedElement)).Throws<CryptographicException>();
    }

    [Test]
    public async Task Rewrap_WrapsTheKeyOfThePreviousKekWithTheCurrentOne()
    {
        var old = Create(new EncryptionOptions { Key = Key });
        var stored = Stored(new KeyRingXmlEncryptor(old.Current!).Encrypt(Plaintext));
        var rotated = Create(new EncryptionOptions { Key = OtherKey, PreviousKey = Key });

        var (result, xml) = KeyRingXmlEncryptor.Rewrap(stored, rotated);

        await Assert.That(result).IsEqualTo(RewrapResult.Rewrapped);
        await Assert.That(xml).Contains(rotated.Current!.Id).And.DoesNotContain(old.Current!.Id);

        // readable with the current KEK alone, and nothing changes the next time
        var encrypted = XElement.Parse(xml).Descendants().Single(e => e.Name.LocalName == "credibleEncryptedKey");
        var decrypted = Decryptor(Create(new EncryptionOptions { Key = OtherKey })).Decrypt(encrypted);
        await Assert.That(XNode.DeepEquals(decrypted, Plaintext)).IsTrue();
        await Assert.That(KeyRingXmlEncryptor.Rewrap(xml, rotated)).IsEqualTo((RewrapResult.Unchanged, xml));
    }

    [Test]
    public async Task Rewrap_WithAnUnknownKek_IsUnreadable()
    {
        var stored = Stored(
            new KeyRingXmlEncryptor(Create(new EncryptionOptions { Key = Key }).Current!).Encrypt(Plaintext)
        );

        var (result, xml) = KeyRingXmlEncryptor.Rewrap(stored, Create(new EncryptionOptions { Key = OtherKey }));

        await Assert.That(result).IsEqualTo(RewrapResult.Unreadable);
        await Assert.That(xml).IsEqualTo(stored);
    }

    [Test]
    [Arguments("<key><credibleEncryptedKey kek=\"key:old\" key=\"not base64\">x</credibleEncryptedKey></key>")]
    [Arguments("<key><credibleEncryptedKey kek=\"PREVIOUS\" key=\"AAAA\">x</credibleEncryptedKey></key>")]
    [Arguments("<key><unclosed></key>")]
    public async Task Rewrap_AnInvalidKey_IsUnreadable(string stored)
    {
        var keks = Create(new EncryptionOptions { Key = OtherKey, PreviousKey = Key });
        stored = stored.Replace("PREVIOUS", keks.Previous!.Id).Replace("key:old", keks.Previous.Id);

        await Assert.That(KeyRingXmlEncryptor.Rewrap(stored, keks)).IsEqualTo((RewrapResult.Unreadable, stored));
    }

    [Test]
    public async Task Rewrap_ARevocation_IsUnchanged()
    {
        const string revocation =
            "<revocation version=\"1\"><revocationDate>2026-01-01T00:00:00Z</revocationDate></revocation>";
        var keks = Create(new EncryptionOptions { Key = OtherKey, PreviousKey = Key });

        await Assert.That(KeyRingXmlEncryptor.Rewrap(revocation, keks)).IsEqualTo((RewrapResult.Unchanged, revocation));
    }

    private static KeyEncryptionKeys Create(EncryptionOptions options) => new(Options.Create(options));

    /// <summary>
    /// A key as data protection stores it: the encrypted element inside an encryptedSecret element.
    /// </summary>
    internal static string Stored(Microsoft.AspNetCore.DataProtection.XmlEncryption.EncryptedXmlInfo info)
    {
        XNamespace ns = "http://schemas.asp.net/2015/03/dataProtection";
        return new XElement(
            "key",
            new XElement(
                "descriptor",
                new XElement(
                    ns + "encryptedSecret",
                    new XAttribute("decryptorType", info.DecryptorType.AssemblyQualifiedName!),
                    info.EncryptedElement
                )
            )
        ).ToString(SaveOptions.DisableFormatting);
    }

    private static KeyRingXmlDecryptor Decryptor(KeyEncryptionKeys keks) =>
        new(new ServiceCollection().AddSingleton(keks).BuildServiceProvider());
}
