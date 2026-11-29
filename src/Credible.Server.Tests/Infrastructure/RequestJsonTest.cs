using System.Text;
using Credible.Server.Extensions;
using Credible.Shared.Models;
using Credible.Shared.Models.Environments;
using Credible.Shared.Models.Folders;
using Credible.Shared.Models.Secrets;
using Credible.Shared.Models.Settings;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.ApplicationParts;
using Microsoft.AspNetCore.TestHost;

namespace Credible.Server.Tests.Infrastructure;

/// <summary>
/// Sends JSON bodies through MVC with the server's JSON settings: handler tests skip the deserialization.
/// </summary>
public class RequestJsonTest
{
    private WebApplication _app = null!;
    private HttpClient _client = null!;

    [Before(Test)]
    public async Task StartAsync()
    {
        var builder = WebApplication.CreateSlimBuilder();
        builder.WebHost.UseTestServer();
        builder
            .Services.AddControllers()
            .AddCredibleApiJson()
            .ConfigureApplicationPartManager(x =>
            {
                x.ApplicationParts.Clear();
                x.ApplicationParts.Add(new AssemblyPart(typeof(RequestJsonTestController).Assembly));
            });

        _app = builder.Build();
        _app.MapControllers();
        await _app.StartAsync();
        _client = _app.GetTestClient();
    }

    [After(Test)]
    public async Task StopAsync()
    {
        _client.Dispose();
        await _app.DisposeAsync();
    }

    [Test]
    [Arguments("""{"changes":null}""", "Changes")]
    [Arguments("""{"changes":[null]}""", "Changes")]
    [Arguments("""{"changes":[null,{"key":"Credible:Authentication:AllowRegistration","value":"true"}]}""", "Changes")]
    [Arguments("""{"changes":[{"key":null,"value":"x"}]}""", "Changes[0].Key")]
    [Arguments("""{}""", "Changes")]
    public async Task Null_WhereTheRequestDoesNotAllowIt_IsABadRequest(string json, string propertyName)
    {
        var error = await PostRefusedAsync("settings", json);

        await Assert.That(error.Message).IsEqualTo("Invalid request");
        await Assert.That(error.Details).Count().IsEqualTo(1);
        await Assert.That(error.Details[0].PropertyName).IsEqualTo(propertyName);
        // a readable message, not the JsonException's
        await Assert.That(error.Details[0].Description).DoesNotContain("LineNumber");
    }

    [Test]
    public async Task NullItem_InAnEnumerable_IsABadRequest()
    {
        var uid = Guid.NewGuid();

        var error = await PostRefusedAsync("permissions", $$"""{"uid":"{{uid}}","permissions":[null]}""");

        await Assert.That(error.Details[0].PropertyName).IsEqualTo("Permissions");
        await Assert.That(error.Details[0].Description).IsEqualTo("'Permissions' can't contain null items.");
    }

    [Test]
    public async Task NullProperty_IsDescribed()
    {
        var error = await PostRefusedAsync("settings", """{"changes":null}""");

        await Assert.That(error.Details[0].Description).IsEqualTo("'Changes' can't be null or has the wrong type.");
    }

    [Test]
    public async Task InvalidJson_IsABadRequest()
    {
        var error = await PostRefusedAsync("settings", """{"changes":[""");

        await Assert.That(error.Details[0].Description).IsEqualTo("The request body isn't valid JSON.");
    }

    [Test]
    public async Task OptionalProperties_AcceptNull()
    {
        var response = await PostAsync("environments", """{"name":"Test","description":null,"sortOrder":1}""");

        await Assert.That(response.StatusCode).IsEqualTo(HttpStatusCode.OK);
        await Assert.That(await response.Content.ReadAsStringAsync()).IsEqualTo("Test: no description");
    }

    [Test]
    public async Task OptionalItems_AcceptNull()
    {
        var response = await PostAsync(
            "settings",
            """{"changes":[{"key":"Credible:Authentication:AllowRegistration","value":null}]}"""
        );

        await Assert.That(response.StatusCode).IsEqualTo(HttpStatusCode.NoContent);
    }

    [Test]
    public async Task Response_WithNullInANonNullableProperty_IsStillWritten()
    {
        var response = await _client.GetAsync("request-json/response");

        await Assert.That(response.StatusCode).IsEqualTo(HttpStatusCode.OK);
        await Assert.That(await response.Content.ReadAsStringAsync()).Contains("\"name\":null");
    }

    [Test]
    public async Task MultipartJson_WithNull_IsABadRequest()
    {
        var folderUid = Guid.NewGuid();
        using var content = new MultipartFormDataContent();
        content.Add(
            new StringContent(
                $$"""{"folderUid":"{{folderUid}}","name":null,"value":"x"}""",
                Encoding.UTF8,
                "application/json"
            ),
            "request"
        );

        var response = await _client.PostAsync("request-json/secrets", content);

        await Assert.That(response.StatusCode).IsEqualTo(HttpStatusCode.BadRequest);
        var error = await response.Content.ReadFromJsonAsync<ErrorResponse>();
        await Assert.That(error!.Details[0].PropertyName).IsEqualTo("Name");
    }

    [Test]
    public async Task MultipartJson_WithOptionalNull_IsBound()
    {
        var folderUid = Guid.NewGuid();
        using var content = new MultipartFormDataContent();
        content.Add(
            new StringContent(
                $$"""{"folderUid":"{{folderUid}}","name":"Secret","value":null}""",
                Encoding.UTF8,
                "application/json"
            ),
            "request"
        );

        var response = await _client.PostAsync("request-json/secrets", content);

        await Assert.That(response.StatusCode).IsEqualTo(HttpStatusCode.OK);
        await Assert.That(await response.Content.ReadAsStringAsync()).IsEqualTo("Secret");
    }

    private Task<HttpResponseMessage> PostAsync(string action, string json) =>
        _client.PostAsync($"request-json/{action}", new StringContent(json, Encoding.UTF8, "application/json"));

    private async Task<ErrorResponse> PostRefusedAsync(string action, string json)
    {
        var response = await PostAsync(action, json);
        await Assert.That(response.StatusCode).IsEqualTo(HttpStatusCode.BadRequest);
        var error = await response.Content.ReadFromJsonAsync<ErrorResponse>();
        return error!;
    }
}

[ApiController]
[Route("request-json")]
public class RequestJsonTestController : ControllerBase
{
    [HttpPost("settings")]
    public IActionResult Settings(UpdateRuntimeSettingsRequest request) =>
        request.Changes.All(c => c.Key != null!) ? NoContent() : Problem();

    [HttpPost("permissions")]
    public IActionResult Permissions(UpdateFolderPermissionsRequest request) => Ok(request.Permissions.Count());

    [HttpPost("environments")]
    public string Environments(CreateEnvironmentRequest request) =>
        $"{request.Name}: {request.Description ?? "no description"}";

    [HttpPost("secrets")]
    public string Secrets([FromMultipartJson] CreateSecretRequest request) => request.Name;

    [HttpGet("response")]
    public CreateEnvironmentRequest NullName() => new(null!, null, 0);
}
