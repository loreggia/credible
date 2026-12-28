using System.Security.Cryptography;
using Credible.Shared.Transport;
using Microsoft.JSInterop;

namespace Credible.Server.UI.Utilities;

/// <summary>
/// The admin UI's transport session (see <see cref="TransportProtocol"/>): started with the first API call and
/// renewed when the server refuses it. The key pair and the session key stay in WebCrypto (<see cref="ModulePath"/>).
/// </summary>
/// <remarks>
/// The crypto runs in WebCrypto instead of .NET because .NET on WebAssembly has no ECDH or AES-GCM
/// (<see cref="TransportCrypto"/> is not supported in the browser). WebCrypto is native and needs no extra
/// library, and its keys are non-extractable, so the session key never sits in JavaScript or WebAssembly memory.
/// </remarks>
public sealed class TransportSessionService : TransportSessionProvider, IAsyncDisposable
{
    /// <summary>
    /// The JavaScript module with the crypto.
    /// </summary>
    public const string ModulePath = "./js/Transport.js";

    /// <summary>
    /// The name of the HTTP client of the handshake: the API, without authentication or transport handler.
    /// </summary>
    public const string ClientName = "Transport";

    private readonly IJSRuntime _jsRuntime;
    private IJSObjectReference? _module;
    private JsTransportSession? _previous;

    public TransportSessionService(IHttpClientFactory httpClientFactory, IJSRuntime jsRuntime)
        // relative to the API's base address, which may be below a path base
        : base(() => httpClientFactory.CreateClient(ClientName), TransportProtocol.HandshakeRoute)
    {
        _jsRuntime = jsRuntime;
    }

    public async ValueTask DisposeAsync()
    {
        if (_module != null)
        {
            try
            {
                await _module.DisposeAsync();
            }
            catch (JSDisconnectedException)
            {
                // the page is gone, and the keys with it
            }
        }

        Dispose();
    }

    protected override async Task<ITransportSession> StartSessionAsync(CancellationToken cancellationToken)
    {
        KeyPair keyPair;
        try
        {
            _module ??= await _jsRuntime.InvokeAsync<IJSObjectReference>("import", cancellationToken, ModulePath);
            keyPair = await _module.InvokeAsync<KeyPair>("createKeyPair", cancellationToken);
        }
        catch (JSException ex)
        {
            throw new CryptographicException(
                string.Format(CultureInfo.CurrentCulture, CommonTexts.TransportUnavailable, ex.Message),
                ex
            );
        }

        try
        {
            var (serverPublicKey, ticket) = await HandshakeAsync(keyPair.PublicKey, cancellationToken);
            await _module.InvokeVoidAsync(
                "deriveSession",
                cancellationToken,
                keyPair.Id,
                keyPair.PublicKey,
                serverPublicKey,
                TransportProtocol.KeyInfo.ToArray()
            );
            return new JsTransportSession(_module, keyPair.Id, ticket);
        }
        catch (JSException ex)
        {
            await ForgetAsync(keyPair.Id);
            throw new CryptographicException(
                string.Format(CultureInfo.CurrentCulture, CommonTexts.TransportSessionFailed, ex.Message),
                ex
            );
        }
        catch
        {
            await ForgetAsync(keyPair.Id);
            throw;
        }
    }

    /// <summary>
    /// Forgets the session before the replaced one: the replaced one's key is kept for the responses still on their way.
    /// </summary>
    protected override async ValueTask OnReplacedAsync(ITransportSession replaced)
    {
        if (_previous != null)
        {
            await ForgetAsync(_previous.Id);
        }

        _previous = (JsTransportSession)replaced;
    }

    private async Task ForgetAsync(string id)
    {
        try
        {
            await _module!.InvokeVoidAsync("forget", id);
        }
        catch (JSException)
        {
            // the key stays in the page until it's closed
        }
    }

    /// <summary>
    /// A key pair created in WebCrypto: its id and its public key.
    /// </summary>
    /// <param name="Id">The key pair's id in the module.</param>
    /// <param name="PublicKey">The public key, an uncompressed point.</param>
    public sealed record KeyPair(string Id, byte[] PublicKey);

    /// <summary>
    /// A session whose key is in WebCrypto.
    /// </summary>
    private sealed record JsTransportSession(IJSObjectReference Module, string Id, string Ticket) : ITransportSession
    {
        public ValueTask<byte[]> SealAsync(
            byte[] plaintext,
            TransportDirection direction,
            CancellationToken cancellationToken = default
        ) => InvokeAsync("seal", plaintext, direction, cancellationToken);

        public ValueTask<byte[]> OpenAsync(
            byte[] sealedValue,
            TransportDirection direction,
            CancellationToken cancellationToken = default
        ) => InvokeAsync("open", sealedValue, direction, cancellationToken);

        /// <summary>
        /// Seals or opens a value in WebCrypto; its errors (e.g. a changed value) become
        /// <see cref="CryptographicException"/>s, like in .NET.
        /// </summary>
        private async ValueTask<byte[]> InvokeAsync(
            string function,
            byte[] value,
            TransportDirection direction,
            CancellationToken cancellationToken
        )
        {
            try
            {
                return await Module.InvokeAsync<byte[]>(
                    function,
                    cancellationToken,
                    Id,
                    TransportProtocol.AssociatedData(direction),
                    value
                );
            }
            catch (JSException ex)
            {
                var text = function == "open" ? CommonTexts.TransportOpenFailed : CommonTexts.TransportSealFailed;
                throw new CryptographicException(string.Format(CultureInfo.CurrentCulture, text, ex.Message), ex);
            }
        }
    }
}
