using System.Runtime.Versioning;

namespace Credible.Shared.Transport;

/// <summary>
/// The CLI's transport sessions: the session key is kept in .NET (<see cref="CryptoTransportSession"/>).
/// </summary>
[UnsupportedOSPlatform("browser")]
public sealed class HandshakeTransportSessionProvider : TransportSessionProvider
{
    /// <summary>
    /// Creates the provider.
    /// </summary>
    /// <param name="createClient">Creates the HTTP client of the handshake: the server's URL as its base address,
    /// without the transport handler. It's disposed after the handshake.</param>
    public HandshakeTransportSessionProvider(Func<HttpClient> createClient)
        : base(createClient, TransportProtocol.HandshakePath) { }

    protected override async Task<ITransportSession> StartSessionAsync(CancellationToken cancellationToken)
    {
        using var key = TransportCrypto.CreateKeyPair();
        var publicKey = TransportCrypto.ExportPublicKey(key);
        var (serverPublicKey, ticket) = await HandshakeAsync(publicKey, cancellationToken);
        var sessionKey = TransportCrypto.DeriveSessionKey(key, serverPublicKey, publicKey, serverPublicKey);
        return new CryptoTransportSession(ticket, sessionKey);
    }
}
