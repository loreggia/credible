using System.Net;
using System.Text;
using Credible.CLI.Login;

namespace Credible.CLI.Tests;

/// <summary>
/// A stub of the server's OpenID Connect endpoints: discovery, key set, token (client credentials, refresh, the
/// authorization code and the device flow), device authorization and revocation. It records the requests.
/// </summary>
public sealed class StubOidcServer : HttpMessageHandler
{
    public const string Url = "https://credible.test";

    public const string DeviceGrant = "urn:ietf:params:oauth:grant-type:device_code";

    private int _pendingDeviceAnswers = 2;

    /// <summary>
    /// The paths of all requests.
    /// </summary>
    public List<string> Requests { get; } = [];

    /// <summary>
    /// Runs before a request with its path is answered, e.g. to throw as a dropped connection.
    /// </summary>
    public Action<string>? OnRequest { get; set; }

    /// <summary>
    /// Runs after a request with its path was answered.
    /// </summary>
    public Action<string>? OnAnswered { get; set; }

    public HttpStatusCode DiscoveryStatus { get; set; } = HttpStatusCode.OK;

    /// <summary>
    /// The refresh token of the default token response.
    /// </summary>
    public string RefreshToken { get; set; } = "refresh-token";

    public HttpStatusCode TokenStatus { get; set; } = HttpStatusCode.OK;

    /// <summary>
    /// The token endpoint's answer; null for an access token, valid for an hour, and <see cref="RefreshToken"/>.
    /// </summary>
    public string? TokenResponse { get; set; }

    /// <summary>
    /// The forms of the token requests.
    /// </summary>
    public List<Dictionary<string, string>> TokenForms { get; } = [];

    /// <summary>
    /// The Authorization header of the last token request.
    /// </summary>
    public string? TokenAuthorization { get; private set; }

    /// <summary>
    /// The device flow's answer after two pending ones: tokens (null) or an error.
    /// </summary>
    public string? DeviceAnswer { get; set; }

    public Dictionary<string, string>? DeviceForm { get; private set; }

    public HttpStatusCode RevokeStatus { get; set; } = HttpStatusCode.OK;

    public Dictionary<string, string>? RevokeForm { get; private set; }

    protected override async Task<HttpResponseMessage> SendAsync(
        HttpRequestMessage request,
        CancellationToken cancellationToken
    )
    {
        var path = request.RequestUri!.AbsolutePath;
        lock (Requests)
        {
            Requests.Add(path);
        }

        OnRequest?.Invoke(path);
        var response = await AnswerAsync(request, path, cancellationToken);
        OnAnswered?.Invoke(path);
        return response;
    }

    private async Task<HttpResponseMessage> AnswerAsync(
        HttpRequestMessage request,
        string path,
        CancellationToken cancellationToken
    )
    {
        switch (path)
        {
            case "/.well-known/openid-configuration":
                return Json(
                    DiscoveryStatus,
                    $$"""
                    {
                      "issuer": "{{Url}}/",
                      "authorization_endpoint": "{{Url}}/connect/authorize",
                      "device_authorization_endpoint": "{{Url}}/connect/device",
                      "token_endpoint": "{{Url}}/connect/token",
                      "revocation_endpoint": "{{Url}}/connect/revoke",
                      "jwks_uri": "{{Url}}/.well-known/jwks"
                    }
                    """
                );
            case "/.well-known/jwks":
                return Json(HttpStatusCode.OK, """{"keys":[]}""");
            case "/connect/device":
                DeviceForm = await ReadFormAsync(request, cancellationToken);
                return Json(
                    HttpStatusCode.OK,
                    $$"""
                    {
                      "device_code": "device-code",
                      "user_code": "ABCD-EFGH",
                      "verification_uri": "{{Url}}/connect/verify",
                      "verification_uri_complete": "{{Url}}/connect/verify?user_code=ABCD-EFGH",
                      "expires_in": 600,
                      "interval": 5
                    }
                    """
                );
            case "/connect/token":
                var form = await ReadFormAsync(request, cancellationToken);
                lock (TokenForms)
                {
                    TokenForms.Add(form);
                }

                TokenAuthorization = request.Headers.Authorization?.ToString();
                if (form["grant_type"] == DeviceGrant)
                {
                    if (_pendingDeviceAnswers-- > 0)
                    {
                        return Json(HttpStatusCode.BadRequest, """{"error":"authorization_pending"}""");
                    }

                    if (DeviceAnswer != null)
                    {
                        return Json(HttpStatusCode.BadRequest, $$"""{"error":"{{DeviceAnswer}}"}""");
                    }
                }

                return Json(
                    TokenStatus,
                    TokenResponse
                        ?? $$"""{"access_token":"access-token","refresh_token":"{{RefreshToken}}","token_type":"Bearer","expires_in":3600}"""
                );
            case "/connect/revoke":
                RevokeForm = await ReadFormAsync(request, cancellationToken);
                return RevokeStatus == HttpStatusCode.OK
                    ? new HttpResponseMessage(HttpStatusCode.OK)
                    : Json(RevokeStatus, """{"error":"invalid_request"}""");
            default:
                return new HttpResponseMessage(HttpStatusCode.NotFound);
        }
    }

    private static async Task<Dictionary<string, string>> ReadFormAsync(
        HttpRequestMessage request,
        CancellationToken cancellationToken
    ) => LoopbackListener.ParseQuery(await request.Content!.ReadAsStringAsync(cancellationToken));

    private static HttpResponseMessage Json(HttpStatusCode status, string json) =>
        new(status) { Content = new StringContent(json, Encoding.UTF8, "application/json") };
}
