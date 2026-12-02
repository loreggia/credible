using System.Net;
using System.Net.Http.Headers;
using System.Text;
using System.Text.Json.Nodes;

namespace Credible.Shared.Transport;

/// <summary>
/// The client side of the transport encryption, for the CLI and the admin UI: sends the session ticket with every API
/// call, starts a new session and sends the request again once if the server refuses the ticket, and opens the sealed
/// values of the responses, so the callers get plain JSON and files. Sealing sensitive request values is left to
/// <see cref="PrepareRequestAsync"/>.
/// </summary>
/// <remarks>
/// Works on <see cref="JsonNode"/>s without type information, so it's trim and AOT safe.
/// </remarks>
public class TransportHandler : DelegatingHandler
{
    private readonly ITransportSessionProvider _sessions;

    /// <summary>
    /// Creates the handler.
    /// </summary>
    /// <param name="sessions">Gets the session.</param>
    public TransportHandler(ITransportSessionProvider sessions)
    {
        _sessions = sessions;
    }

    /// <summary>
    /// Whether a request is an API call that uses the session: under <c>/api/</c>, except the handshake.
    /// </summary>
    /// <param name="request">The request.</param>
    public static bool IsApiCall(HttpRequestMessage request) =>
        request.RequestUri is { } uri
        && uri.AbsolutePath.Contains("/api/", StringComparison.OrdinalIgnoreCase)
        && !uri.AbsolutePath.EndsWith(TransportProtocol.HandshakeRoute, StringComparison.OrdinalIgnoreCase);

    protected override async Task<HttpResponseMessage> SendAsync(
        HttpRequestMessage request,
        CancellationToken cancellationToken
    )
    {
        if (!IsApiCall(request))
        {
            return await base.SendAsync(request, cancellationToken);
        }

        // kept, so the request can be sealed again for a new session
        var original = request.Content;
        if (original != null)
        {
            await original.LoadIntoBufferAsync(cancellationToken);
        }

        var session = await _sessions.GetAsync(cancellationToken);
        var response = await SendWithSessionAsync(request, original, session, cancellationToken);
        if (IsSessionError(response))
        {
            response.Dispose();
            session = await _sessions.RenewAsync(session, cancellationToken);
            response = await SendWithSessionAsync(request, original, session, cancellationToken);
        }

        await OpenResponseAsync(response, session, cancellationToken);
        return response;
    }

    /// <summary>
    /// Seals the sensitive values of a request's content. Does nothing by default: the CLI sends no sensitive values.
    /// </summary>
    /// <param name="content">The content as the caller created it.</param>
    /// <param name="session">The session.</param>
    /// <param name="cancellationToken">The cancellation token.</param>
    /// <returns>The content to send.</returns>
    protected virtual Task<HttpContent> PrepareRequestAsync(
        HttpContent content,
        ITransportSession session,
        CancellationToken cancellationToken
    ) => Task.FromResult(content);

    private async Task<HttpResponseMessage> SendWithSessionAsync(
        HttpRequestMessage request,
        HttpContent? original,
        ITransportSession session,
        CancellationToken cancellationToken
    )
    {
        request.Headers.Remove(TransportProtocol.SessionHeader);
        request.Headers.TryAddWithoutValidation(TransportProtocol.SessionHeader, session.Ticket);
        var prepared = original == null ? null : await PrepareRequestAsync(original, session, cancellationToken);
        request.Content = prepared;
        try
        {
            return await base.SendAsync(request, cancellationToken);
        }
        finally
        {
            // the caller gets its request back as it was, e.g. to send it again
            request.Content = original;
            if (!ReferenceEquals(prepared, original))
            {
                prepared?.Dispose();
            }
        }
    }

    private static bool IsSessionError(HttpResponseMessage response) =>
        response.StatusCode == HttpStatusCode.BadRequest
        && response.Headers.TryGetValues(TransportProtocol.ErrorHeader, out var values)
        && values.Contains(TransportProtocol.Errors.Session);

    private static async Task OpenResponseAsync(
        HttpResponseMessage response,
        ITransportSession session,
        CancellationToken cancellationToken
    )
    {
        var mediaType = response.Content.Headers.ContentType?.MediaType;
        if (mediaType == TransportProtocol.SealedContentType)
        {
            var sealedFile = await response.Content.ReadAsByteArrayAsync(cancellationToken);
            var packed = await session.OpenAsync(sealedFile, TransportDirection.Response, cancellationToken);
            var (contentType, content) = TransportProtocol.UnpackFile(packed);
            response.Content = Replace(response.Content, new ByteArrayContent(content), contentType);
            return;
        }

        if (mediaType == null || !mediaType.EndsWith("json", StringComparison.OrdinalIgnoreCase))
        {
            return;
        }

        var json = await response.Content.ReadAsStringAsync(cancellationToken);
        if (!json.Contains(TransportProtocol.SealedProperty, StringComparison.Ordinal))
        {
            return;
        }

        var root = JsonNode.Parse(json);
        root = await OpenValuesAsync(root, session, cancellationToken);
        response.Content = Replace(
            response.Content,
            new StringContent(root?.ToJsonString() ?? "null", Encoding.UTF8),
            mediaType
        );
    }

    /// <summary>
    /// Replaces every sealed value (<c>{"$sealed": "..."}</c>) in a JSON node with the opened string.
    /// </summary>
    private static async Task<JsonNode?> OpenValuesAsync(
        JsonNode? node,
        ITransportSession session,
        CancellationToken cancellationToken
    )
    {
        switch (node)
        {
            case JsonObject obj when TransportJson.GetSealedValue(obj) is { } sealedValue:
                var plaintext = await session.OpenAsync(
                    Convert.FromBase64String(sealedValue),
                    TransportDirection.Response,
                    cancellationToken
                );
                return JsonValue.Create(Encoding.UTF8.GetString(plaintext));

            case JsonObject obj:
                foreach (var (name, child) in obj.ToList())
                {
                    var opened = await OpenValuesAsync(child, session, cancellationToken);
                    if (!ReferenceEquals(opened, child))
                    {
                        obj[name] = opened;
                    }
                }

                return obj;

            case JsonArray array:
                for (var i = 0; i < array.Count; i++)
                {
                    var child = array[i];
                    var opened = await OpenValuesAsync(child, session, cancellationToken);
                    if (!ReferenceEquals(opened, child))
                    {
                        array[i] = opened;
                    }
                }

                return array;

            default:
                return node;
        }
    }

    private static HttpContent Replace(HttpContent old, HttpContent replacement, string contentType)
    {
        foreach (var header in old.Headers)
        {
            if (
                !header.Key.Equals("Content-Type", StringComparison.OrdinalIgnoreCase)
                && !header.Key.Equals("Content-Length", StringComparison.OrdinalIgnoreCase)
            )
            {
                replacement.Headers.TryAddWithoutValidation(header.Key, header.Value);
            }
        }

        replacement.Headers.ContentType = MediaTypeHeaderValue.Parse(contentType);
        old.Dispose();
        return replacement;
    }
}
