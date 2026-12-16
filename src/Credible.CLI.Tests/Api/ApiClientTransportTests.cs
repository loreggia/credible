using System.Net;
using System.Text;
using System.Text.Json.Nodes;
using Credible.CLI.Api;
using Credible.CLI.Infrastructure;
using Credible.Shared.Models.Secrets;
using Credible.Shared.Models.Transforms;
using Credible.Shared.Transport;
using Credible.Tests.Common;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Http;

namespace Credible.CLI.Tests.Api;

/// <summary>
/// The API client with the CLI's services (<see cref="Program.ConfigureServices"/>) against a server that seals the
/// sensitive values: the commands get them opened.
/// </summary>
public sealed class ApiClientTransportTests : IDisposable
{
    private readonly FakeTransportServer _server = new();
    private readonly ServiceProvider _services;

    public ApiClientTransportTests()
    {
        var configuration = new ConfigurationManager();
        configuration.AddInMemoryCollection(
            new Dictionary<string, string?> { ["Credible:Server:Url"] = "https://credible.test" }
        );

        var services = new ServiceCollection();
        Program.ConfigureServices(services, configuration);
        services.AddSingleton<IAuthenticationService>(new StaticToken());
        // every HTTP client of the CLI goes to the fake server
        services.ConfigureAll<HttpClientFactoryOptions>(options =>
            options.HttpMessageHandlerBuilderActions.Add(builder => builder.PrimaryHandler = _server)
        );
        _services = services.BuildServiceProvider();
    }

    private IApiClient Api => _services.GetRequiredService<IApiClient>();

    public void Dispose() => _services.Dispose();

    [Test]
    public async Task SecretValue_IsOpened()
    {
        _server.Respond = (_, key) =>
            FakeTransportServer.SealedJson(
                key!,
                $$"""{"uid":"{{Guid.NewGuid()}}","name":"Db","value":{0},"version":3}""",
                "p@ssw0rd"
            );

        var secret = await Api.GetSecretValueAsync("Apps/Db", null);

        await Assert.That(secret.Value).IsEqualTo("p@ssw0rd");
        await Assert.That(secret.Version).IsEqualTo(3);
        await Assert.That(_server.Handshakes).IsEqualTo(1);
        // with the bearer token and the session ticket
        var call = _server.Calls.Single();
        await Assert.That(call.Ticket).IsEqualTo("ticket-1");
        await Assert.That(call.Request.Headers.Authorization!.Parameter).IsEqualTo("token");
    }

    [Test]
    public async Task SetSecretValue_SealsTheValueAndTheFile()
    {
        var parts = new Dictionary<string, (string? ContentType, byte[] Content)>();
        byte[]? sessionKey = null;
        _server.Respond = (request, key) =>
        {
            // the request as sent: the handler gives the caller its own content back afterwards
            sessionKey = key;
            foreach (var part in (MultipartFormDataContent)request.Content!)
            {
                parts[part.Headers.ContentDisposition!.Name!.Trim('"')] = (
                    part.Headers.ContentType?.MediaType,
                    part.ReadAsByteArrayAsync().GetAwaiter().GetResult()
                );
            }

            return new HttpResponseMessage(HttpStatusCode.OK)
            {
                Content = new StringContent(
                    $$"""{"uid":"{{Guid.NewGuid()}}","name":"Db","version":2,"created":false}""",
                    Encoding.UTF8,
                    "application/json"
                ),
            };
        };

        var response = await Api.SetSecretValueAsync(
            new SetSecretValueRequest("Apps/Db", "p@ssw0rd", "staging"),
            new SecretFileUpload("cert.pem", "application/x-pem-file", "-----BEGIN"u8.ToArray())
        );

        await Assert.That(response.Version).IsEqualTo(2);
        var json = JsonNode.Parse(parts["request"].Content)!;
        await Assert.That(json["path"]!.GetValue<string>()).IsEqualTo("Apps/Db");
        await Assert.That(json["environment"]!.GetValue<string>()).IsEqualTo("staging");
        var sealedValue = TransportJson.GetSealedValue(json["value"]!.AsObject())!;
        await Assert
            .That(
                Encoding.UTF8.GetString(
                    TransportCrypto.Open(sessionKey!, Convert.FromBase64String(sealedValue), TransportDirection.Request)
                )
            )
            .IsEqualTo("p@ssw0rd");

        var (contentType, file) = parts[SecretFileParts.Default];
        await Assert.That(contentType).IsEqualTo(TransportProtocol.SealedContentType);
        var (fileType, content) = TransportProtocol.UnpackFile(
            TransportCrypto.Open(sessionKey!, file, TransportDirection.Request)
        );
        await Assert.That(fileType).IsEqualTo("application/x-pem-file");
        await Assert.That(Encoding.UTF8.GetString(content)).IsEqualTo("-----BEGIN");
    }

    [Test]
    public async Task TransformOutput_IsOpened()
    {
        _server.Respond = (_, key) =>
            FakeTransportServer.SealedJson(key!, """{"success":true,"output":{0},"warnings":[]}""", "password=s3cret");

        var result = await Api.ExecuteTransformAsync(new ExecuteTransformRequest("app", "password=${secret:Db}"));

        await Assert.That(result.Output).IsEqualTo("password=s3cret");
    }

    [Test]
    public async Task File_IsOpened()
    {
        _server.Respond = (_, key) =>
            FakeTransportServer.SealedFile(key!, "application/x-pem-file", "-----BEGIN"u8.ToArray());

        using var destination = new MemoryStream();
        await Api.DownloadSecretFileAsync(Guid.NewGuid(), null, null, destination);

        await Assert.That(Encoding.UTF8.GetString(destination.ToArray())).IsEqualTo("-----BEGIN");
    }

    [Test]
    public async Task ExpiredSession_IsRenewed()
    {
        _server.Respond = (_, key) =>
            FakeTransportServer.SealedJson(
                key!,
                $$"""{"uid":"{{Guid.NewGuid()}}","name":"Db","value":{0} }""",
                "p@ssw0rd"
            );
        await Api.GetSecretValueAsync("Apps/Db", null);
        _server.ExpireNextSession = true;

        var secret = await Api.GetSecretValueAsync("Apps/Db", null);

        await Assert.That(secret.Value).IsEqualTo("p@ssw0rd");
        await Assert.That(_server.Handshakes).IsEqualTo(2);
    }

    [Test]
    public async Task ServerError_IsStillReported()
    {
        _server.Respond = (_, _) =>
            new HttpResponseMessage(HttpStatusCode.Gone)
            {
                Content = new StringContent(
                    """{"message":"v2 of Db is revoked.","details":[]}""",
                    Encoding.UTF8,
                    "application/json"
                ),
            };

        var ex = await Assert.ThrowsAsync<ApiRequestException>(() => Api.GetSecretValueAsync("Apps/Db", null));

        await Assert.That(ex!.Message).Contains("v2 of Db is revoked.");
    }

    private sealed class StaticToken : IAuthenticationService
    {
        public AuthenticationMethod GetMethod() => AuthenticationMethod.ClientCredentials;

        public Task<AccessToken> GetAccessTokenAsync(CancellationToken cancellationToken = default) =>
            Task.FromResult(new AccessToken("token", DateTimeOffset.UtcNow.AddHours(1)));
    }
}
