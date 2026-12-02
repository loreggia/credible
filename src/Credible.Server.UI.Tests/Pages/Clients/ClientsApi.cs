using System.Collections.Concurrent;
using System.Net;
using Credible.Shared.Models;
using Credible.Shared.Models.Clients;

namespace Credible.Server.UI.Tests.Pages.Clients;

/// <summary>
/// The server's client endpoints for the client page and dialogs; records the requests.
/// </summary>
internal sealed class ClientsApi : HttpMessageHandler
{
    public const string PrivateKey = "-----BEGIN PRIVATE KEY-----\ngenerated\n-----END PRIVATE KEY-----";

    public static readonly ClientKeyInfo Key1 = new("key-1", "ES256", DateTimeOffset.UtcNow.AddDays(-10));
    public static readonly ClientKeyInfo Key2 = new("key-2", "ES256", DateTimeOffset.UtcNow.AddDays(-1));

    public ConcurrentQueue<string> Requests { get; } = new();

    public CreateClientRequest? Created { get; private set; }

    public AddClientKeyRequest? Added { get; private set; }

    protected override async Task<HttpResponseMessage> SendAsync(
        HttpRequestMessage request,
        CancellationToken cancellationToken
    )
    {
        var path = request.RequestUri!.AbsolutePath["/api/v1/".Length..];
        Requests.Enqueue($"{request.Method} {path}");

        if (request.Method == HttpMethod.Get && path == "Clients")
        {
            return Json(
                new ListResponse<ClientListItem>(1, [new ClientListItem("client-1", "Build agent", [Key1, Key2])]),
                GeneratedJsonContext.Default.ListResponseClientListItem
            );
        }

        if (request.Method == HttpMethod.Post && path == "Clients")
        {
            Created = await request.Content!.ReadFromJsonAsync(
                GeneratedJsonContext.Default.CreateClientRequest,
                cancellationToken
            );
            return Json(
                new CreateClientResponse(
                    Created!.Name,
                    "client-2",
                    new ClientKeyInfo("new-key", "ES256", DateTimeOffset.UtcNow),
                    Created.PublicKey == null ? PrivateKey : null
                ),
                GeneratedJsonContext.Default.CreateClientResponse
            );
        }

        if (request.Method == HttpMethod.Post && path == "Clients/client-1/Keys")
        {
            Added = await request.Content!.ReadFromJsonAsync(
                GeneratedJsonContext.Default.AddClientKeyRequest,
                cancellationToken
            );
            return Json(
                new ClientKeyResponse(
                    new ClientKeyInfo("key-3", "ES256", DateTimeOffset.UtcNow),
                    Added!.PublicKey == null ? PrivateKey : null
                ),
                GeneratedJsonContext.Default.ClientKeyResponse
            );
        }

        if (request.Method == HttpMethod.Put && path == "Clients/client-1/RegenerateKey")
        {
            return Json(
                new ClientKeyResponse(new ClientKeyInfo("key-3", "ES256", DateTimeOffset.UtcNow), PrivateKey),
                GeneratedJsonContext.Default.ClientKeyResponse
            );
        }

        if (request.Method == HttpMethod.Delete)
        {
            return new HttpResponseMessage(HttpStatusCode.OK);
        }

        return new HttpResponseMessage(HttpStatusCode.NotFound);
    }

    private static HttpResponseMessage Json<T>(T value, System.Text.Json.Serialization.Metadata.JsonTypeInfo<T> type) =>
        new(HttpStatusCode.OK) { Content = JsonContent.Create(value, type) };
}
