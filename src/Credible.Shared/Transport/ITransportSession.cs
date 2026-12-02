namespace Credible.Shared.Transport;

/// <summary>
/// A transport session of a client: its ticket and its session key, which seals and opens values.
/// </summary>
public interface ITransportSession
{
    /// <summary>
    /// The ticket, sent in <see cref="TransportProtocol.SessionHeader"/>.
    /// </summary>
    string Ticket { get; }

    /// <summary>
    /// Seals a value (see <see cref="TransportCrypto.Seal"/>).
    /// </summary>
    /// <param name="plaintext">The value.</param>
    /// <param name="direction">Which way it travels.</param>
    /// <param name="cancellationToken">The cancellation token.</param>
    ValueTask<byte[]> SealAsync(
        byte[] plaintext,
        TransportDirection direction,
        CancellationToken cancellationToken = default
    );

    /// <summary>
    /// Opens a sealed value (see <see cref="TransportCrypto.Open"/>).
    /// </summary>
    /// <param name="sealedValue">The sealed value.</param>
    /// <param name="direction">Which way it travelled.</param>
    /// <param name="cancellationToken">The cancellation token.</param>
    ValueTask<byte[]> OpenAsync(
        byte[] sealedValue,
        TransportDirection direction,
        CancellationToken cancellationToken = default
    );
}
