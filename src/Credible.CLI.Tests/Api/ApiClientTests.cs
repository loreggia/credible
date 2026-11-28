using System.Net;
using System.Text;
using Credible.CLI.Api;
using Credible.Shared.Models.Transforms;

namespace Credible.CLI.Tests.Api;

public class ApiClientTests
{
    [Test]
    public async Task ErrorResponse_MessageAndDetails_AreUsed()
    {
        var client = CreateClient(
            HttpStatusCode.BadRequest,
            """{"message":"Validation failed.","details":[{"description":"Required.","propertyName":"Name"},{"description":"Other."}]}"""
        );

        var exception = await Assert.ThrowsAsync<ApiRequestException>(() => client.GetSecretValueAsync("a/b", null));

        await Assert.That(exception!.StatusCode).IsEqualTo(HttpStatusCode.BadRequest);
        await Assert
            .That(exception.Message)
            .IsEqualTo($"Validation failed.{Environment.NewLine}  Name: Required.{Environment.NewLine}  Other.");
    }

    [Test]
    public async Task ErrorResponse_WithoutBody_UsesStatusCode()
    {
        var client = CreateClient(HttpStatusCode.Forbidden, null);

        var exception = await Assert.ThrowsAsync<ApiRequestException>(() => client.TestConnectionAsync());

        await Assert.That(exception!.StatusCode).IsEqualTo(HttpStatusCode.Forbidden);
        await Assert.That(exception.ServerMessage).IsNull();
        await Assert.That(exception.Message).IsEqualTo("The server responded with 403 (Forbidden).");
    }

    [Test]
    public async Task ErrorResponse_NotJson_UsesStatusCode()
    {
        var client = CreateClient(HttpStatusCode.BadGateway, "<html>proxy error</html>", "text/html");

        var exception = await Assert.ThrowsAsync<ApiRequestException>(() =>
            client.DownloadSecretFileAsync(Guid.NewGuid(), null, null, Stream.Null)
        );

        await Assert.That(exception!.ServerMessage).IsNull();
    }

    [Test]
    public async Task Success_ReturnsCamelCaseResponse()
    {
        var uid = Guid.NewGuid();
        var client = CreateClient(HttpStatusCode.OK, $$"""{"uid":"{{uid}}","name":"Secret","value":"Value"}""");

        var response = await client.GetSecretValueAsync("a/b", null);

        await Assert.That(response.Uid).IsEqualTo(uid);
        await Assert.That(response.Value).IsEqualTo("Value");
    }

    [Test]
    [Arguments(null, "/api/v1/Secrets/Apps/My%20Db")]
    [Arguments("staging", "/api/v1/Secrets/Apps/My%20Db?environment=staging")]
    public async Task SecretValue_PassesTheEnvironment(string? environment, string expected)
    {
        var handler = new StubHandler(
            HttpStatusCode.OK,
            """{"uid":"00000000-0000-0000-0000-000000000001","name":"Db"}""",
            "application/json"
        );
        var client = new ApiClient(new HttpClient(handler) { BaseAddress = new Uri("https://credible.test") });

        await client.GetSecretValueAsync("Apps/My Db", environment);

        await Assert.That(handler.LastRequest!.RequestUri!.PathAndQuery).IsEqualTo(expected);
    }

    [Test]
    [Arguments("Apps/My Web/appsettings", "/api/v1/Transforms/Execute/Apps/My%20Web/appsettings")]
    [Arguments("appsettings", "/api/v1/Transforms/Execute/appsettings")]
    [Arguments(
        "0f8fad5b-d9cb-469f-a165-70867728950e",
        "/api/v1/Transforms/0f8fad5b-d9cb-469f-a165-70867728950e/Execute"
    )]
    public async Task ExecuteTransform_ByPathOrUid(string transform, string expected)
    {
        var handler = new StubHandler(HttpStatusCode.OK, """{"success":true,"output":"x"}""", "application/json");
        var client = new ApiClient(new HttpClient(handler) { BaseAddress = new Uri("https://credible.test") });

        await client.ExecuteTransformAsync(new ExecuteTransformRequest(transform, "input"));

        await Assert.That(handler.LastRequest!.RequestUri!.AbsolutePath).IsEqualTo(expected);
    }

    [Test]
    [Arguments("staging", 2, "/api/v1/Secrets/Apps/Db?environment=staging&version=2")]
    [Arguments(null, 2, "/api/v1/Secrets/Apps/Db?version=2")]
    public async Task SecretValue_PassesTheVersion(string? environment, int version, string expected)
    {
        var handler = new StubHandler(
            HttpStatusCode.OK,
            """{"uid":"00000000-0000-0000-0000-000000000001","name":"Db"}""",
            "application/json"
        );
        var client = new ApiClient(new HttpClient(handler) { BaseAddress = new Uri("https://credible.test") });

        await client.GetSecretValueAsync("Apps/Db", environment, version);

        await Assert.That(handler.LastRequest!.RequestUri!.PathAndQuery).IsEqualTo(expected);
    }

    private static ApiClient CreateClient(
        HttpStatusCode statusCode,
        string? body,
        string mediaType = "application/json"
    )
    {
        var handler = new StubHandler(statusCode, body, mediaType);
        return new ApiClient(new HttpClient(handler) { BaseAddress = new Uri("https://credible.test") });
    }

    private sealed class StubHandler(HttpStatusCode statusCode, string? body, string mediaType) : HttpMessageHandler
    {
        public HttpRequestMessage? LastRequest { get; private set; }

        protected override Task<HttpResponseMessage> SendAsync(
            HttpRequestMessage request,
            CancellationToken cancellationToken
        )
        {
            LastRequest = request;
            var response = new HttpResponseMessage(statusCode);
            if (body is not null)
            {
                response.Content = new StringContent(body, Encoding.UTF8, mediaType);
            }
            return Task.FromResult(response);
        }
    }
}
