using System.Net;
using System.Text;
using System.Text.Json.Nodes;
using Credible.Shared.Models;
using Credible.Shared.Transport;

namespace Credible.Tests.Common;

/// <summary>
/// A server for the clients' transport handling: answers the handshake like the real server (ECDH with an ephemeral
/// key, a ticket per session) and the API calls with <see cref="Respond"/>, which gets the session key of the call.
/// </summary>
public sealed class FakeTransportServer : HttpMessageHandler
{
    private readonly Dictionary<string, byte[]> _sessions = [];

    /// <summary>
    /// Answers an API call; the key is the session's, or null if the call has no (valid) session.
    /// </summary>
    public Func<HttpRequestMessage, byte[]?, HttpResponseMessage> Respond { get; set; } =
        (_, _) => new HttpResponseMessage(HttpStatusCode.NotFound);

    /// <summary>
    /// The number of handshakes.
    /// </summary>
    public int Handshakes { get; private set; }

    /// <summary>
    /// The API calls, with the ticket they sent.
    /// </summary>
    public List<(HttpRequestMessage Request, string? Ticket)> Calls { get; } = [];

    /// <summary>
    /// Whether the next API call's session is refused as expired, so the client starts a new one.
    /// </summary>
    public bool ExpireNextSession { get; set; }

    /// <summary>
    /// A JSON response with sealed values: each <c>{0}</c>, <c>{1}</c>, ... in <paramref name="json"/> is replaced with
    /// the sealed form of the value.
    /// </summary>
    /// <param name="key">The session key.</param>
    /// <param name="json">The JSON, with placeholders for the sealed values.</param>
    /// <param name="values">The sensitive values.</param>
    public static HttpResponseMessage SealedJson(byte[] key, string json, params string[] values)
    {
        for (var i = 0; i < values.Length; i++)
        {
            var sealedValue = TransportCrypto.Seal(key, Encoding.UTF8.GetBytes(values[i]), TransportDirection.Response);
            json = json.Replace("{" + i + "}", TransportJson.CreateSealedValue(sealedValue).ToJsonString());
        }

        return new HttpResponseMessage(HttpStatusCode.OK)
        {
            Content = new StringContent(json, Encoding.UTF8, "application/json"),
        };
    }

    /// <summary>
    /// A sealed file response.
    /// </summary>
    /// <param name="key">The session key.</param>
    /// <param name="contentType">The file's content type.</param>
    /// <param name="content">The file.</param>
    public static HttpResponseMessage SealedFile(byte[] key, string contentType, byte[] content) =>
        new(HttpStatusCode.OK)
        {
            Content = new ByteArrayContent(
                TransportCrypto.Seal(key, TransportProtocol.PackFile(contentType, content), TransportDirection.Response)
            )
            {
                Headers = { ContentType = new(TransportProtocol.SealedContentType) },
            },
        };

    protected override async Task<HttpResponseMessage> SendAsync(
        HttpRequestMessage request,
        CancellationToken cancellationToken
    )
    {
        if (request.RequestUri!.AbsolutePath.EndsWith(TransportProtocol.HandshakePath, StringComparison.Ordinal))
        {
            return await HandshakeAsync(request, cancellationToken);
        }

        var ticket = request.Headers.TryGetValues(TransportProtocol.SessionHeader, out var values)
            ? values.Single()
            : null;
        Calls.Add((request, ticket));

        if (ticket != null && ExpireNextSession)
        {
            ExpireNextSession = false;
            _sessions.Remove(ticket);
        }

        if (ticket != null && !_sessions.ContainsKey(ticket))
        {
            var refused = new HttpResponseMessage(HttpStatusCode.BadRequest)
            {
                Content = JsonContent.Create(
                    new ErrorResponse("The transport session is invalid or expired."),
                    GeneratedJsonContext.Default.ErrorResponse
                ),
            };
            refused.Headers.Add(TransportProtocol.ErrorHeader, TransportProtocol.Errors.Session);
            return refused;
        }

        return Respond(request, ticket == null ? null : _sessions[ticket]);
    }

    private async Task<HttpResponseMessage> HandshakeAsync(
        HttpRequestMessage request,
        CancellationToken cancellationToken
    )
    {
        Handshakes++;
        var body = JsonNode.Parse(await request.Content!.ReadAsStringAsync(cancellationToken))!;
        var clientPublicKey = Convert.FromBase64String(body["publicKey"]!.GetValue<string>());

        using var serverKey = TransportCrypto.CreateKeyPair();
        var serverPublicKey = TransportCrypto.ExportPublicKey(serverKey);
        var ticket = $"ticket-{Handshakes}";
        _sessions[ticket] = TransportCrypto.DeriveSessionKey(
            serverKey,
            clientPublicKey,
            clientPublicKey,
            serverPublicKey
        );

        var response = new JsonObject
        {
            ["publicKey"] = Convert.ToBase64String(serverPublicKey),
            ["session"] = ticket,
            ["expiresAt"] = DateTimeOffset.UtcNow.AddHours(12).ToString("O"),
        };
        return new HttpResponseMessage(HttpStatusCode.OK)
        {
            Content = new StringContent(response.ToJsonString(), Encoding.UTF8, "application/json"),
        };
    }
}
