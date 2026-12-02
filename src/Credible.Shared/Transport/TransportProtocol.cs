using System.Buffers.Binary;
using System.Buffers.Text;
using System.Text;

namespace Credible.Shared.Transport;

/// <summary>
/// Which way a sealed value travels; part of its associated data, so a value sealed by the client can't be passed off as
/// one sealed by the server or the other way round.
/// </summary>
public enum TransportDirection
{
    /// <summary>
    /// From the client to the server.
    /// </summary>
    Request,

    /// <summary>
    /// From the server to the client.
    /// </summary>
    Response,
}

/// <summary>
/// The transport encryption of sensitive values (version 1). The client sends an ephemeral P-256 public key to
/// <see cref="HandshakePath"/>; the server answers with its own ephemeral public key and a session ticket. Both derive
/// the session key: HKDF-SHA256 over the ECDH shared secret (the x-coordinate), with the two public keys as salt and
/// <see cref="KeyInfo"/> as info. The client sends the ticket with every API call (<see cref="SessionHeader"/>); the
/// sensitive values (<see cref="SensitiveAttribute"/>) then travel sealed with AES-256-GCM: in JSON as
/// <c>{"$sealed": "&lt;base64&gt;"}</c>, files as <see cref="SealedContentType"/> bodies or multipart parts.
/// </summary>
/// <remarks>
/// Without crypto, so the admin UI (WebCrypto in JavaScript) can use it too; see <see cref="TransportCrypto"/> for the
/// .NET implementation.
/// </remarks>
public static class TransportProtocol
{
    /// <summary>
    /// The handshake endpoint, relative to the API's base address (<c>api/v1/</c>).
    /// </summary>
    public const string HandshakeRoute = "Transport/Sessions";

    /// <summary>
    /// The handshake endpoint, relative to the server.
    /// </summary>
    public const string HandshakePath = "/api/v1/" + HandshakeRoute;

    /// <summary>
    /// The request header with the session ticket.
    /// </summary>
    public const string SessionHeader = "Credible-Session";

    /// <summary>
    /// The response header that says why the transport failed, with one of the <see cref="Errors"/>.
    /// </summary>
    public const string ErrorHeader = "Credible-Transport-Error";

    /// <summary>
    /// The content type of a sealed file (body or multipart part).
    /// </summary>
    public const string SealedContentType = "application/vnd.credible.sealed";

    /// <summary>
    /// The property of the JSON object that replaces a sealed value.
    /// </summary>
    public const string SealedProperty = "$sealed";

    /// <summary>
    /// The length of a public key: an uncompressed P-256 point (0x04, X, Y).
    /// </summary>
    public const int PublicKeySize = 65;

    /// <summary>
    /// The length of the session key, in bytes.
    /// </summary>
    public const int KeySize = 32;

    /// <summary>
    /// The length of a nonce, in bytes.
    /// </summary>
    public const int NonceSize = 12;

    /// <summary>
    /// The length of an authentication tag, in bytes.
    /// </summary>
    public const int TagSize = 16;

    /// <summary>
    /// The bytes sealing adds to a value: the nonce and the tag.
    /// </summary>
    public const int Overhead = NonceSize + TagSize;

    /// <summary>
    /// How long a session is valid.
    /// </summary>
    public static readonly TimeSpan SessionLifetime = TimeSpan.FromHours(12);

    /// <summary>
    /// The HKDF info of the session key.
    /// </summary>
    public static ReadOnlySpan<byte> KeyInfo => "Credible transport v1"u8;

    /// <summary>
    /// The values of <see cref="ErrorHeader"/>.
    /// </summary>
    public static class Errors
    {
        /// <summary>
        /// The session ticket is missing, invalid or expired: do a new handshake and send the request again.
        /// </summary>
        public const string Session = "session";

        /// <summary>
        /// The request would carry sensitive values in plain text, which the server refuses (<c>Required</c> mode).
        /// </summary>
        public const string Required = "required";
    }

    /// <summary>
    /// The associated data of a sealed value.
    /// </summary>
    /// <param name="direction">Which way the value travels.</param>
    public static byte[] AssociatedData(TransportDirection direction) =>
        Encoding.UTF8.GetBytes(
            "Credible sealed v1\n" + (direction == TransportDirection.Request ? "request" : "response")
        );

    /// <summary>
    /// The HKDF salt of the session key: the client's and the server's public key.
    /// </summary>
    /// <param name="clientPublicKey">The client's public key.</param>
    /// <param name="serverPublicKey">The server's public key.</param>
    public static byte[] Salt(ReadOnlySpan<byte> clientPublicKey, ReadOnlySpan<byte> serverPublicKey) =>
        [.. clientPublicKey, .. serverPublicKey];

    /// <summary>
    /// Packs a file for sealing: its content type (2-byte big-endian length, UTF-8) and its bytes.
    /// </summary>
    /// <param name="contentType">The file's content type.</param>
    /// <param name="content">The file.</param>
    /// <returns>The packed file.</returns>
    public static byte[] PackFile(string contentType, ReadOnlySpan<byte> content)
    {
        var type = Encoding.UTF8.GetBytes(contentType);
        if (type.Length > ushort.MaxValue)
        {
            throw new ArgumentException("The content type is too long.", nameof(contentType));
        }

        var packed = new byte[2 + type.Length + content.Length];
        BinaryPrimitives.WriteUInt16BigEndian(packed, (ushort)type.Length);
        type.CopyTo(packed, 2);
        content.CopyTo(packed.AsSpan(2 + type.Length));
        return packed;
    }

    /// <summary>
    /// Unpacks a file packed by <see cref="PackFile"/>.
    /// </summary>
    /// <param name="packed">The packed file.</param>
    /// <returns>The file's content type and bytes.</returns>
    /// <exception cref="FormatException">The data isn't a packed file.</exception>
    public static (string ContentType, byte[] Content) UnpackFile(ReadOnlySpan<byte> packed)
    {
        if (packed.Length < 2)
        {
            throw new FormatException("The sealed file is invalid.");
        }

        var length = BinaryPrimitives.ReadUInt16BigEndian(packed);
        if (packed.Length < 2 + length)
        {
            throw new FormatException("The sealed file is invalid.");
        }

        return (Encoding.UTF8.GetString(packed.Slice(2, length)), packed[(2 + length)..].ToArray());
    }

    /// <summary>
    /// Encodes bytes as base64url without padding, e.g. for the session ticket in a header.
    /// </summary>
    /// <param name="data">The bytes.</param>
    public static string ToBase64Url(ReadOnlySpan<byte> data) => Base64Url.EncodeToString(data);

    /// <summary>
    /// Decodes base64url from <see cref="ToBase64Url"/>.
    /// </summary>
    /// <param name="value">The encoded bytes.</param>
    /// <returns>The bytes, or null if <paramref name="value"/> isn't base64url.</returns>
    public static byte[]? FromBase64Url(string value)
    {
        return Base64Url.IsValid(value) ? Base64Url.DecodeFromChars(value) : null;
    }
}
