using System.Runtime.Versioning;

namespace Credible.Shared.Transport;

/// <summary>
/// A transport session with the session key in .NET (<see cref="TransportCrypto"/>).
/// </summary>
/// <param name="ticket">The ticket.</param>
/// <param name="key">The session key.</param>
/// <remarks>
/// Not supported in the browser: .NET on WebAssembly has no AES-GCM (<see cref="TransportCrypto"/> throws
/// <see cref="PlatformNotSupportedException"/> there). The admin UI's sessions keep the key in WebCrypto instead.
/// </remarks>
[UnsupportedOSPlatform("browser")]
public sealed class CryptoTransportSession(string ticket, byte[] key) : ITransportSession
{
    public string Ticket { get; } = ticket;

    /// <summary>
    /// The session key.
    /// </summary>
    public byte[] Key { get; } = key;

    public ValueTask<byte[]> SealAsync(
        byte[] plaintext,
        TransportDirection direction,
        CancellationToken cancellationToken = default
    ) => ValueTask.FromResult(TransportCrypto.Seal(Key, plaintext, direction));

    public ValueTask<byte[]> OpenAsync(
        byte[] sealedValue,
        TransportDirection direction,
        CancellationToken cancellationToken = default
    ) => ValueTask.FromResult(TransportCrypto.Open(Key, sealedValue, direction));
}
