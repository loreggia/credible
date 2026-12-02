using System.Net;
using System.Text;
using System.Text.Json.Nodes;
using Credible.Shared.Transport;

namespace Credible.Shared.Tests.Transport;

/// <summary>
/// The clients' transport handling (<see cref="TransportHandler"/> with <see cref="HandshakeTransportSessionProvider"/>)
/// against a server that seals its sensitive values.
/// </summary>
public class TransportHandlerTest : IDisposable
{
    private readonly FakeTransportServer _server = new();
    private readonly HttpClient _client;

    private readonly HandshakeTransportSessionProvider _sessions;

    public TransportHandlerTest()
    {
        _sessions = new HandshakeTransportSessionProvider(() =>
            new HttpClient(_server, disposeHandler: false) { BaseAddress = new Uri("https://credible.test") }
        );
        _client = new HttpClient(new TransportHandler(_sessions) { InnerHandler = _server })
        {
            BaseAddress = new Uri("https://credible.test"),
        };
    }

    public void Dispose()
    {
        _client.Dispose();
        _sessions.Dispose();
        _server.Dispose();
    }

    [Test]
    public async Task SealedValues_AreOpened_AlsoNested()
    {
        _server.Respond = (_, key) =>
            FakeTransportServer.SealedJson(
                key!,
                """{"name":"Db","value":{0},"overrides":[{"value":{1}},{"value":null}]}""",
                "default",
                "prod"
            );

        var json = JsonNode.Parse(await _client.GetStringAsync("/api/v1/Secrets/Apps/Db"))!;

        await Assert.That(json["name"]!.GetValue<string>()).IsEqualTo("Db");
        await Assert.That(json["value"]!.GetValue<string>()).IsEqualTo("default");
        await Assert.That(json["overrides"]![0]!["value"]!.GetValue<string>()).IsEqualTo("prod");
        await Assert.That(json["overrides"]![1]!["value"]).IsNull();
    }

    [Test]
    public async Task ApiCalls_SendTheSessionTicket_OneHandshakeForAll()
    {
        _server.Respond = (_, _) => new HttpResponseMessage(HttpStatusCode.OK) { Content = new StringContent("[]") };

        await _client.GetStringAsync("/api/v1/Folders");
        await _client.GetStringAsync("/api/v1/Environments");

        await Assert.That(_server.Handshakes).IsEqualTo(1);
        await Assert.That(_server.Calls.Select(c => c.Ticket ?? "none")).IsEquivalentTo(["ticket-1", "ticket-1"]);
    }

    [Test]
    public async Task OtherCalls_AreSentAsTheyAre()
    {
        _server.Respond = (_, _) => new HttpResponseMessage(HttpStatusCode.OK) { Content = new StringContent("{}") };

        await _client.GetStringAsync("/.well-known/openid-configuration");

        await Assert.That(_server.Handshakes).IsEqualTo(0);
        await Assert.That(_server.Calls.Single().Ticket).IsNull();
    }

    [Test]
    public async Task SealedFile_IsOpened_WithItsContentTypeAndFileName()
    {
        _server.Respond = (_, key) =>
        {
            var response = FakeTransportServer.SealedFile(key!, "application/x-pem-file", "-----BEGIN"u8.ToArray());
            response.Content.Headers.ContentDisposition = new("attachment") { FileName = "cert.pem" };
            return response;
        };

        using var response = await _client.GetAsync("/api/v1/Secrets/File/" + Guid.NewGuid());

        await Assert.That(await response.Content.ReadAsStringAsync()).IsEqualTo("-----BEGIN");
        await Assert.That(response.Content.Headers.ContentType!.MediaType).IsEqualTo("application/x-pem-file");
        await Assert.That(response.Content.Headers.ContentDisposition!.FileName).IsEqualTo("cert.pem");
    }

    [Test]
    public async Task ExpiredSession_IsRenewed_AndTheRequestSentAgain()
    {
        var bodies = new List<string>();
        _server.Respond = (request, key) =>
        {
            bodies.Add(request.Content?.ReadAsStringAsync().Result ?? "");
            return FakeTransportServer.SealedJson(key!, """{"success":true,"output":{0}}""", "password=s3cret");
        };
        await _client.GetStringAsync("/api/v1/Folders");
        _server.ExpireNextSession = true;

        using var response = await _client.PostAsync(
            "/api/v1/Transforms/Execute/app",
            new StringContent("""{"input":"x"}""", Encoding.UTF8, "application/json")
        );

        var json = JsonNode.Parse(await response.Content.ReadAsStringAsync())!;
        await Assert.That(json["output"]!.GetValue<string>()).IsEqualTo("password=s3cret");
        await Assert.That(_server.Handshakes).IsEqualTo(2);
        await Assert
            .That(_server.Calls.Select(c => c.Ticket ?? "none"))
            .IsEquivalentTo(["ticket-1", "ticket-1", "ticket-2"]);
        // the body is sent again
        await Assert.That(bodies.Last()).IsEqualTo("""{"input":"x"}""");
    }

    [Test]
    public async Task TheRequest_GetsItsOwnContentBack_AndThePreparedOneIsDisposed()
    {
        string? sent = null;
        _server.Respond = (request, _) =>
        {
            sent = request.Content!.ReadAsStringAsync().Result;
            return new HttpResponseMessage(HttpStatusCode.OK) { Content = new StringContent("{}") };
        };
        var handler = new PreparingHandler(_sessions) { InnerHandler = _server };
        using var client = new HttpClient(handler, disposeHandler: false);
        using var original = new StringContent("plain");
        using var request = new HttpRequestMessage(HttpMethod.Post, "https://credible.test/api/v1/Test")
        {
            Content = original,
        };

        using var response = await client.SendAsync(request);

        await Assert.That(sent).IsEqualTo("prepared");
        await Assert.That(request.Content).IsSameReferenceAs(original);
        await Assert.That(async () => await handler.Prepared!.ReadAsStringAsync()).Throws<ObjectDisposedException>();
    }

    [Test]
    public async Task Errors_AreKept()
    {
        _server.Respond = (_, _) =>
            new HttpResponseMessage(HttpStatusCode.NotFound)
            {
                Content = new StringContent("""{"message":"Not found"}""", Encoding.UTF8, "application/json"),
            };

        using var response = await _client.GetAsync("/api/v1/Secrets/Apps/Missing");

        await Assert.That(response.StatusCode).IsEqualTo(HttpStatusCode.NotFound);
        await Assert.That(await response.Content.ReadAsStringAsync()).IsEqualTo("""{"message":"Not found"}""");
    }

    [Test]
    public async Task HandshakeFails_ThrowsHttpRequestException()
    {
        var failing = new HandshakeTransportSessionProvider(() =>
            new HttpClient(new StatusHandler(HttpStatusCode.NotFound))
            {
                BaseAddress = new Uri("https://credible.test"),
            }
        );

        await Assert
            .ThrowsAsync<HttpRequestException>(async () => await failing.GetAsync())
            .And.HasProperty(ex => ex.StatusCode)
            .IsEqualTo(HttpStatusCode.NotFound);
    }

    private sealed class PreparingHandler(ITransportSessionProvider sessions) : TransportHandler(sessions)
    {
        public HttpContent? Prepared { get; private set; }

        protected override Task<HttpContent> PrepareRequestAsync(
            HttpContent content,
            ITransportSession session,
            CancellationToken cancellationToken
        )
        {
            Prepared = new StringContent("prepared");
            return Task.FromResult(Prepared);
        }
    }

    private sealed class StatusHandler(HttpStatusCode status) : HttpMessageHandler
    {
        protected override Task<HttpResponseMessage> SendAsync(
            HttpRequestMessage request,
            CancellationToken cancellationToken
        ) => Task.FromResult(new HttpResponseMessage(status));
    }
}
