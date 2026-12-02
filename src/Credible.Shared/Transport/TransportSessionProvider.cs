using Credible.Shared.Models;
using Credible.Shared.Models.Transport;

namespace Credible.Shared.Transport;

/// <summary>
/// Gets a client's transport session: started with the handshake (see <see cref="TransportProtocol"/>) on the first API
/// call, and renewed when the server refuses it. The subclass creates and keeps the keys (<see cref="StartSessionAsync"/>).
/// </summary>
public abstract class TransportSessionProvider : ITransportSessionProvider, IDisposable
{
    private readonly Func<HttpClient> _createClient;
    private readonly string _handshakeUri;
    private readonly SemaphoreSlim _semaphore = new(1, 1);
    private ITransportSession? _session;

    /// <summary>
    /// Creates the provider.
    /// </summary>
    /// <param name="createClient">Creates the HTTP client of the handshake, without the transport handler. It's disposed
    /// after the handshake.</param>
    /// <param name="handshakeUri">The handshake endpoint, relative to the client's base address.</param>
    protected TransportSessionProvider(Func<HttpClient> createClient, string handshakeUri)
    {
        _createClient = createClient;
        _handshakeUri = handshakeUri;
    }

    public async ValueTask<ITransportSession> GetAsync(CancellationToken cancellationToken = default) =>
        Volatile.Read(ref _session) ?? await StartAsync(null, cancellationToken);

    public ValueTask<ITransportSession> RenewAsync(
        ITransportSession expired,
        CancellationToken cancellationToken = default
    ) => new(StartAsync(expired, cancellationToken));

    public void Dispose()
    {
        Dispose(true);
        GC.SuppressFinalize(this);
    }

    /// <summary>
    /// Starts a session: creates a key pair, exchanges public keys with the server (<see cref="HandshakeAsync"/>) and
    /// derives the session key.
    /// </summary>
    /// <param name="cancellationToken">The cancellation token.</param>
    /// <returns>The session.</returns>
    protected abstract Task<ITransportSession> StartSessionAsync(CancellationToken cancellationToken);

    /// <summary>
    /// Called when a new session replaced <paramref name="replaced"/>. Requests sent with it may still be waiting for
    /// their responses, so its key must stay usable for now.
    /// </summary>
    /// <param name="replaced">The replaced session.</param>
    protected virtual ValueTask OnReplacedAsync(ITransportSession replaced) => ValueTask.CompletedTask;

    /// <summary>
    /// Sends the client's public key to the server.
    /// </summary>
    /// <param name="publicKey">The client's public key, an uncompressed point.</param>
    /// <param name="cancellationToken">The cancellation token.</param>
    /// <returns>The server's public key and the session ticket.</returns>
    /// <exception cref="HttpRequestException">The server refused the handshake.</exception>
    protected async Task<(byte[] ServerPublicKey, string Ticket)> HandshakeAsync(
        byte[] publicKey,
        CancellationToken cancellationToken
    )
    {
        using var client = _createClient();
        using var response = await client.PostAsJsonAsync(
            _handshakeUri,
            new CreateTransportSessionRequest(Convert.ToBase64String(publicKey)),
            GeneratedJsonContext.Default.CreateTransportSessionRequest,
            cancellationToken
        );
        if (!response.IsSuccessStatusCode)
        {
            throw new HttpRequestException(
                $"The transport session couldn't be started ({(int)response.StatusCode}), check that the server is up "
                    + "to date.",
                null,
                response.StatusCode
            );
        }

        var started = await response.Content.ReadFromJsonAsync(
            GeneratedJsonContext.Default.CreateTransportSessionResponse,
            cancellationToken
        ) ?? throw new HttpRequestException("The server sent an empty handshake response.");
        return (Convert.FromBase64String(started.PublicKey), started.Session);
    }

    protected virtual void Dispose(bool disposing)
    {
        if (disposing)
        {
            _semaphore.Dispose();
        }
    }

    private async Task<ITransportSession> StartAsync(ITransportSession? expired, CancellationToken cancellationToken)
    {
        await _semaphore.WaitAsync(cancellationToken);
        try
        {
            // another request started one meanwhile
            if (_session != null && _session != expired)
            {
                return _session;
            }

            var session = await StartSessionAsync(cancellationToken);
            var replaced = _session;
            Volatile.Write(ref _session, session);
            if (replaced != null)
            {
                await OnReplacedAsync(replaced);
            }

            return session;
        }
        finally
        {
            _semaphore.Release();
        }
    }
}
