namespace Credible.Shared.Transport;

/// <summary>
/// Gets a client's transport session, doing the handshake when there's none yet.
/// </summary>
public interface ITransportSessionProvider
{
    /// <summary>
    /// Gets the current session, or starts one.
    /// </summary>
    /// <param name="cancellationToken">The cancellation token.</param>
    ValueTask<ITransportSession> GetAsync(CancellationToken cancellationToken = default);

    /// <summary>
    /// Starts a new session because the server refused <paramref name="expired"/>, unless another request already
    /// replaced it.
    /// </summary>
    /// <param name="expired">The refused session.</param>
    /// <param name="cancellationToken">The cancellation token.</param>
    ValueTask<ITransportSession> RenewAsync(ITransportSession expired, CancellationToken cancellationToken = default);
}
