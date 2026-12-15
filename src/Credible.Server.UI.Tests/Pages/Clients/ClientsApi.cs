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

    public static readonly FederatedCredentialInfo Federated1 = new(
        Guid.Parse("11111111-1111-1111-1111-111111111111"),
        "GitHub main",
        FederatedProvider.GitHub,
        "https://token.actions.githubusercontent.com",
        "https://server/",
        "repo:acme/app:ref:refs/heads/main",
        new Dictionary<string, string>(),
        null
    );

    public ConcurrentQueue<string> Requests { get; } = new();

    /// <summary>
    /// The last federated credential sent to be added or updated.
    /// </summary>
    public SaveFederatedCredentialRequest? SavedCredential { get; private set; }

    /// <summary>
    /// When set, saving a federated credential fails with this validation error.
    /// </summary>
    public string? SaveError { get; set; }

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
                new ListResponse<ClientListItem>(1, [new ClientListItem("client-1", "Build agent", [Key1, Key2], 1)]),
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

        if (request.Method == HttpMethod.Get && path == "Clients/Federation")
        {
            return Json(
                new FederationSettings(
                    new Dictionary<string, string>
                    {
                        ["GitHub"] = "https://token.actions.githubusercontent.com",
                        ["GitLab"] = "https://gitlab.com",
                    },
                    "https://server/"
                ),
                GeneratedJsonContext.Default.FederationSettings
            );
        }

        if (request.Method == HttpMethod.Get && path == "Clients/client-1/FederatedCredentials")
        {
            return Json<IReadOnlyList<FederatedCredentialInfo>>(
                [Federated1],
                GeneratedJsonContext.Default.IReadOnlyListFederatedCredentialInfo
            );
        }

        if (
            (request.Method == HttpMethod.Post || request.Method == HttpMethod.Put)
            && path.StartsWith("Clients/client-1/FederatedCredentials", StringComparison.Ordinal)
        )
        {
            SavedCredential = await request.Content!.ReadFromJsonAsync(
                GeneratedJsonContext.Default.SaveFederatedCredentialRequest,
                cancellationToken
            );
            if (SaveError != null)
            {
                return Json(
                    new ErrorResponse(SaveError),
                    GeneratedJsonContext.Default.ErrorResponse,
                    HttpStatusCode.BadRequest
                );
            }

            var saved = SavedCredential!;
            return Json(
                new FederatedCredentialInfo(
                    saved.Uid ?? Guid.NewGuid(),
                    saved.Name,
                    saved.Provider,
                    saved.Issuer,
                    saved.Audience,
                    saved.Subject,
                    saved.ClaimConditions ?? new Dictionary<string, string>(),
                    null
                ),
                GeneratedJsonContext.Default.FederatedCredentialInfo
            );
        }

        if (request.Method == HttpMethod.Delete)
        {
            return new HttpResponseMessage(HttpStatusCode.OK);
        }

        return new HttpResponseMessage(HttpStatusCode.NotFound);
    }

    private static HttpResponseMessage Json<T>(
        T value,
        System.Text.Json.Serialization.Metadata.JsonTypeInfo<T> type,
        HttpStatusCode status = HttpStatusCode.OK
    ) => new(status) { Content = JsonContent.Create(value, type) };
}
