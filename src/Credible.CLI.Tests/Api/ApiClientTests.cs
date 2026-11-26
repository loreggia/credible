using System.Net;
using System.Text;
using Credible.CLI.Api;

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

        var exception = await Assert.ThrowsAsync<ApiRequestException>(() => client.GetSecretValueAsync("a/b"));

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
            client.DownloadSecretFileAsync(Guid.NewGuid(), Stream.Null)
        );

        await Assert.That(exception!.ServerMessage).IsNull();
    }

    [Test]
    public async Task Success_ReturnsCamelCaseResponse()
    {
        var uid = Guid.NewGuid();
        var client = CreateClient(HttpStatusCode.OK, $$"""{"uid":"{{uid}}","name":"Secret","value":"Value"}""");

        var response = await client.GetSecretValueAsync("a/b");

        await Assert.That(response.Uid).IsEqualTo(uid);
        await Assert.That(response.Value).IsEqualTo("Value");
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
        protected override Task<HttpResponseMessage> SendAsync(
            HttpRequestMessage request,
            CancellationToken cancellationToken
        )
        {
            var response = new HttpResponseMessage(statusCode);
            if (body is not null)
            {
                response.Content = new StringContent(body, Encoding.UTF8, mediaType);
            }
            return Task.FromResult(response);
        }
    }
}
