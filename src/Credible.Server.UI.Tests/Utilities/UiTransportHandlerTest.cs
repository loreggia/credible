using System.Net;
using System.Net.Http.Headers;
using System.Text;
using System.Text.Json.Nodes;
using Credible.Server.UI.Utilities;
using Credible.Shared.Models;
using Credible.Shared.Models.Folders;
using Credible.Shared.Models.Secrets;
using Credible.Shared.Models.Settings;
using Credible.Shared.Transport;

namespace Credible.Server.UI.Tests.Utilities;

/// <summary>
/// The admin UI's transport handler seals the sensitive request values; the session is a fake that "seals" by
/// prefixing the bytes with 0xAA.
/// </summary>
public class UiTransportHandlerTest : IDisposable
{
    private readonly CapturingHandler _server = new();
    private readonly HttpClient _client;

    public UiTransportHandlerTest()
    {
        _client = new HttpClient(new UiTransportHandler(new FakeSessions()) { InnerHandler = _server })
        {
            BaseAddress = new Uri("https://server/api/v1/"),
        };
    }

    public void Dispose() => _client.Dispose();

    [Test]
    public async Task SensitiveJsonValues_AreSealed_AlsoNested()
    {
        var environment = Guid.NewGuid();
        var request = new CreateSecretRequest(
            Guid.NewGuid(),
            "Db",
            "default",
            [new SecretValueOverride(environment, "prod")]
        );

        await _client.PostAsJsonAsync("Secrets", request, GeneratedJsonContext.Default.CreateSecretRequest);

        var json = JsonNode.Parse(_server.Body!)!;
        await Assert.That(json["name"]!.GetValue<string>()).IsEqualTo("Db");
        await Assert.That(Opened(json["value"])).IsEqualTo("default");
        await Assert.That(Opened(json["overrides"]![0]!["value"])).IsEqualTo("prod");
        await Assert.That(json["overrides"]![0]!["environmentUid"]!.GetValue<Guid>()).IsEqualTo(environment);
        await Assert.That(_server.Body).DoesNotContain("default").And.DoesNotContain("prod");
        await Assert.That(_server.Ticket).IsEqualTo("ticket");
    }

    [Test]
    public async Task SettingValues_AreSealed()
    {
        var request = new UpdateRuntimeSettingsRequest([
            new RuntimeSettingChange("Credible:Email:SendGrid:ApiKey", "SG.key"),
        ]);

        await _client.PutAsJsonAsync(
            "Settings/Runtime",
            request,
            GeneratedJsonContext.Default.UpdateRuntimeSettingsRequest
        );

        var change = JsonNode.Parse(_server.Body!)!["changes"]![0]!;
        await Assert.That(change["key"]!.GetValue<string>()).IsEqualTo("Credible:Email:SendGrid:ApiKey");
        await Assert.That(Opened(change["value"])).IsEqualTo("SG.key");
    }

    [Test]
    public async Task OtherJson_IsSentAsItIs()
    {
        await _client.PostAsJsonAsync(
            "Folders",
            new CreateFolderRequest("Apps", null, null),
            GeneratedJsonContext.Default.CreateFolderRequest
        );

        await Assert
            .That(_server.Body)
            .Contains("\"name\":\"Apps\"")
            .And.DoesNotContain(TransportProtocol.SealedProperty);
    }

    [Test]
    public async Task Multipart_SealsTheJsonPartsValuesAndTheFiles()
    {
        using var content = new MultipartFormDataContent();
        content.Add(
            JsonContent.Create(
                new CreateSecretRequest(Guid.NewGuid(), "Cert", null, null, SecretKind.File),
                GeneratedJsonContext.Default.CreateSecretRequest
            ),
            "request"
        );
        content.Add(
            new ByteArrayContent("-----BEGIN"u8.ToArray()) { Headers = { ContentType = new("text/plain") } },
            SecretFileParts.Default,
            "cert.pem"
        );

        await _client.PostAsync("Secrets", content);

        var parts = _server.Parts!;
        await Assert.That(parts.Count).IsEqualTo(2);
        await Assert.That(parts[0].Headers.ContentDisposition!.Name).IsEqualTo("request");
        await Assert.That(await parts[0].ReadAsStringAsync()).Contains("\"name\":\"Cert\"");

        var file = parts[1];
        await Assert.That(file.Headers.ContentDisposition!.Name).IsEqualTo(SecretFileParts.Default);
        await Assert.That(file.Headers.ContentDisposition.FileName).IsEqualTo("cert.pem");
        await Assert.That(file.Headers.ContentType!.MediaType).IsEqualTo(TransportProtocol.SealedContentType);
        var sealedFile = await file.ReadAsByteArrayAsync();
        await Assert.That(sealedFile[0]).IsEqualTo((byte)0xAA);
        var (contentType, bytes) = TransportProtocol.UnpackFile(sealedFile.AsSpan(1));
        await Assert.That(contentType).IsEqualTo("text/plain");
        await Assert.That(Encoding.UTF8.GetString(bytes)).IsEqualTo("-----BEGIN");
    }

    [Test]
    public async Task SensitiveValuesInDictionaries_AreSealed()
    {
        await _client.PostAsJsonAsync("Test", new Holder(new() { ["a"] = new Inner("one") }));

        var json = JsonNode.Parse(_server.Body!)!;
        await Assert.That(Opened(json["items"]!["a"]!["value"])).IsEqualTo("one");
    }

    [Test]
    public async Task SensitiveValuesBehindObject_FailInsteadOfGoingPlain()
    {
        await Assert.ThrowsAsync<NotSupportedException>(() =>
            _client.PostAsJsonAsync("Test", new Loose(new Inner("one")))
        );

        await Assert.That(_server.Body).IsNull();
    }

    [Test]
    public async Task ResponseValues_AreOpened()
    {
        _server.Response =
            """{"uid":"8c1b1e6a-0000-0000-0000-000000000000","name":"Db","value":{"$sealed":"qnMzY3JldA=="}}""";

        var secret = await _client.GetFromJsonAsync(
            "Secrets/Apps/Db",
            GeneratedJsonContext.Default.GetSecretValueResponse
        );

        await Assert.That(secret!.Value).IsEqualTo("s3cret");
    }

    private static string Opened(JsonNode? sealedValue)
    {
        var bytes = Convert.FromBase64String(TransportJson.GetSealedValue(sealedValue!.AsObject())!);
        return Encoding.UTF8.GetString(bytes.AsSpan(1));
    }

    private sealed record Inner([property: Sensitive] string Value);

    private sealed record Holder(Dictionary<string, Inner> Items);

    private sealed record Loose(object Data);

    private sealed class FakeSessions : ITransportSessionProvider
    {
        private readonly FakeSession _session = new();

        public ValueTask<ITransportSession> GetAsync(CancellationToken cancellationToken = default) => new(_session);

        public ValueTask<ITransportSession> RenewAsync(
            ITransportSession expired,
            CancellationToken cancellationToken = default
        ) => new(_session);
    }

    private sealed class FakeSession : ITransportSession
    {
        public string Ticket => "ticket";

        public ValueTask<byte[]> SealAsync(
            byte[] plaintext,
            TransportDirection direction,
            CancellationToken cancellationToken = default
        ) => new([0xAA, .. plaintext]);

        public ValueTask<byte[]> OpenAsync(
            byte[] sealedValue,
            TransportDirection direction,
            CancellationToken cancellationToken = default
        ) => new(sealedValue[1..]);
    }

    private sealed class CapturingHandler : HttpMessageHandler
    {
        public string? Body { get; private set; }

        public List<HttpContent>? Parts { get; private set; }

        public string? Ticket { get; private set; }

        public string Response { get; set; } = "{}";

        protected override async Task<HttpResponseMessage> SendAsync(
            HttpRequestMessage request,
            CancellationToken cancellationToken
        )
        {
            Ticket = request.Headers.GetValues(TransportProtocol.SessionHeader).Single();
            if (request.Content is MultipartFormDataContent multipart)
            {
                // copied: the handler disposes the sealed content once it's sent
                Parts = [];
                foreach (var part in multipart)
                {
                    var copy = new ByteArrayContent(await part.ReadAsByteArrayAsync(cancellationToken));
                    foreach (var header in part.Headers)
                    {
                        copy.Headers.TryAddWithoutValidation(header.Key, header.Value);
                    }

                    Parts.Add(copy);
                }
            }
            else if (request.Content != null)
            {
                Body = await request.Content.ReadAsStringAsync(cancellationToken);
            }

            return new HttpResponseMessage(HttpStatusCode.OK)
            {
                Content = new StringContent(Response, Encoding.UTF8, new MediaTypeHeaderValue("application/json")),
            };
        }
    }
}
