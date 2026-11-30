using System.Security.Cryptography;
using System.Text;
using System.Xml.Linq;
using Microsoft.AspNetCore.DataProtection.XmlEncryption;

namespace Credible.Server.Encryption;

/// <summary>
/// Encrypts the keys of the ASP.NET Core data protection key ring (stored in the database) with the KEK, for every
/// kind of KEK: each key gets a random AES key, wrapped with the KEK and stored next to it. On startup
/// (<see cref="ExistingDataEncryptor"/>) the keys created before encryption was configured are deleted, and those of the
/// previous KEK are wrapped again with the current one (<see cref="Rewrap"/>).
/// </summary>
public sealed class KeyRingXmlEncryptor : IXmlEncryptor
{
    internal const string ElementName = "credibleEncryptedKey";
    internal static readonly byte[] Aad = "Credible data protection key"u8.ToArray();

    private readonly IKeyEncryptionKey _kek;

    public KeyRingXmlEncryptor(IKeyEncryptionKey kek)
    {
        _kek = kek;
    }

    public EncryptedXmlInfo Encrypt(XElement plaintextElement)
    {
        var key = RandomNumberGenerator.GetBytes(SymmetricKeyEncryptionKey.KeySize);
        var data = AeadEnvelope.Seal(
            key,
            Encoding.UTF8.GetBytes(plaintextElement.ToString(SaveOptions.DisableFormatting)),
            Aad
        );

        var element = new XElement(
            ElementName,
            new XAttribute("kek", _kek.Id),
            new XAttribute("key", Convert.ToBase64String(_kek.Wrap(key))),
            Convert.ToBase64String(data)
        );
        return new EncryptedXmlInfo(element, typeof(KeyRingXmlDecryptor));
    }

    /// <summary>
    /// Wraps the AES keys of a stored data protection key with the current KEK, if another one wraps them. The
    /// encrypted key itself doesn't change.
    /// </summary>
    /// <param name="xml">The stored key, as XML.</param>
    /// <param name="keks">The configured KEKs.</param>
    /// <returns>Whether the key was wrapped again (with the new XML), is already wrapped by the current KEK (or isn't
    /// encrypted by this class), or can't be read: it's wrapped by a KEK that isn't configured, or invalid.</returns>
    public static (RewrapResult Result, string Xml) Rewrap(string xml, KeyEncryptionKeys keks)
    {
        var current = keks.Current ?? throw new InvalidOperationException("No KEK is configured.");
        try
        {
            return RewrapElement(XElement.Parse(xml, LoadOptions.PreserveWhitespace), xml, current, keks);
        }
        catch (Exception ex) when (ex is CryptographicException or FormatException or System.Xml.XmlException)
        {
            return (RewrapResult.Unreadable, xml);
        }
    }

    private static (RewrapResult Result, string Xml) RewrapElement(
        XElement root,
        string xml,
        IKeyEncryptionKey current,
        KeyEncryptionKeys keks
    )
    {
        var result = RewrapResult.Unchanged;
        // the element has no namespace of its own, but is serialized inside the data protection namespace
        foreach (var element in root.Descendants().Where(e => e.Name.LocalName == ElementName))
        {
            var kekId = (string?)element.Attribute("kek");
            if (kekId == current.Id)
            {
                continue;
            }

            var kek = kekId == null ? null : keks.Find(kekId);
            if (kek == null)
            {
                return (RewrapResult.Unreadable, xml);
            }

            var key = kek.Unwrap(Convert.FromBase64String((string?)element.Attribute("key") ?? ""));
            element.SetAttributeValue("kek", current.Id);
            element.SetAttributeValue("key", Convert.ToBase64String(current.Wrap(key)));
            result = RewrapResult.Rewrapped;
        }

        return result == RewrapResult.Rewrapped
            ? (result, root.ToString(SaveOptions.DisableFormatting))
            : (result, xml);
    }
}

/// <summary>
/// The result of <see cref="KeyRingXmlEncryptor.Rewrap"/>.
/// </summary>
public enum RewrapResult
{
    /// <summary>
    /// The key is already wrapped by the current KEK, or isn't encrypted by <see cref="KeyRingXmlEncryptor"/>.
    /// </summary>
    Unchanged,

    /// <summary>
    /// The key was wrapped by the previous KEK and is now wrapped by the current one.
    /// </summary>
    Rewrapped,

    /// <summary>
    /// The key can't be read anymore: it's wrapped by a KEK that isn't configured, or it's invalid.
    /// </summary>
    Unreadable,
}

/// <summary>
/// Decrypts the keys encrypted by <see cref="KeyRingXmlEncryptor"/>, with the current or the previous KEK. Created by
/// the data protection system, which passes the service provider.
/// </summary>
public sealed class KeyRingXmlDecryptor : IXmlDecryptor
{
    private readonly KeyEncryptionKeys _keks;

    public KeyRingXmlDecryptor(IServiceProvider services)
    {
        _keks = services.GetRequiredService<KeyEncryptionKeys>();
    }

    public XElement Decrypt(XElement encryptedElement)
    {
        var kekId = (string?)encryptedElement.Attribute("kek") ?? throw Invalid();
        var wrappedKey = (string?)encryptedElement.Attribute("key") ?? throw Invalid();
        var kek = _keks.Find(kekId)
            ?? throw new CryptographicException(
                $"The data protection key is encrypted with the key-encryption key '{kekId}', which isn't configured."
            );

        var key = kek.Unwrap(Convert.FromBase64String(wrappedKey));
        var data = AeadEnvelope.Open(key, Convert.FromBase64String(encryptedElement.Value), KeyRingXmlEncryptor.Aad);
        return XElement.Parse(Encoding.UTF8.GetString(data));
    }

    private static CryptographicException Invalid() => new("The encrypted data protection key is invalid.");
}
