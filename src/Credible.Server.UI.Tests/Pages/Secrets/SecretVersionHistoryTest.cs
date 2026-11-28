using System.Net;
using Credible.Server.UI.Pages.Secrets.Components;
using Credible.Shared.Models;
using Credible.Shared.Models.Secrets;
using Microsoft.Extensions.DependencyInjection;

namespace Credible.Server.UI.Tests.Pages.Secrets;

public class SecretVersionHistoryTest : UiTest
{
    private static readonly Guid SecretUid = Guid.NewGuid();

    private readonly Api _api = new();

    public SecretVersionHistoryTest()
    {
        Context.Services.AddSingleton(new HttpClient(_api) { BaseAddress = new Uri("https://server/api/v1/") });
    }

    [Test]
    public async Task ListsTheVersions_NewestFirst_OnlyOlderOnesCanBeRestored()
    {
        var component = Render<SecretVersionHistory>(p =>
            p.Add(x => x.SecretUid, SecretUid).Add(x => x.Environment, "staging")
        );
        component.WaitForElement("[data-version='2']");

        await Assert
            .That(component.FindAll("[data-version]").Select(e => e.TextContent))
            .IsEquivalentTo(["v2", "v1", "v0"]);
        await Assert.That(component.FindAll("[aria-label='Restore v2']")).IsEmpty();
        await Assert.That(component.FindAll("[aria-label='Restore v1']")).Count().IsEqualTo(1);
        await Assert.That(_api.Requests).Contains("GET /api/v1/Secrets/" + SecretUid + "/Versions?environment=staging");
    }

    [Test]
    public async Task RevokedVersions_AreMarked_AndCanNotBeShownOrRestored()
    {
        var component = Render<SecretVersionHistory>(p => p.Add(x => x.SecretUid, SecretUid));
        component.WaitForElement("[data-version='0']");

        await Assert.That(component.FindAll("[data-revoked]")).Count().IsEqualTo(1);
        await Assert.That(component.FindAll("[aria-label='Show v0']")).IsEmpty();
        await Assert.That(component.FindAll("[aria-label='Restore v0']")).IsEmpty();
    }

    [Test]
    public async Task Show_ReadsTheVersionsValue()
    {
        var component = Render<SecretVersionHistory>(p => p.Add(x => x.SecretUid, SecretUid));
        component.WaitForElement("[data-version='1']");

        FindByLabel(component, "Show v1").Click();
        component.WaitForElement("[data-testid='version-value']");

        await Assert.That(component.Find("[data-testid='version-value']").OuterHtml).Contains("old");
        await Assert.That(_api.Requests).Contains($"GET /api/v1/Secrets/{SecretUid}/Versions/1");
    }

    [Test]
    public async Task Restore_TellsTheEditor_AndReloads()
    {
        var restored = new List<int>();
        var component = Render<SecretVersionHistory>(p =>
            p.Add(x => x.SecretUid, SecretUid).Add(x => x.OnRestored, v => restored.Add(v))
        );
        component.WaitForElement("[data-version='1']");

        FindByLabel(component, "Restore v1").Click();
        component.WaitForState(() => restored.Count == 1);

        await Assert.That(restored).IsEquivalentTo([3]);
        await Assert.That(ToastMessages).Contains("v1 restored as v3.");
        await Assert.That(_api.Requests.Count(r => r.EndsWith("/Versions"))).IsEqualTo(2);
    }

    [Test]
    public async Task FailedRestore_IsReportedToTheEditor()
    {
        _api.RestoreStatus = HttpStatusCode.Forbidden;
        var errors = new List<ErrorResponse>();
        var component = Render<SecretVersionHistory>(p =>
            p.Add(x => x.SecretUid, SecretUid).Add(x => x.OnError, e => errors.Add(e))
        );
        component.WaitForElement("[data-version='1']");

        FindByLabel(component, "Restore v1").Click();
        component.WaitForState(() => errors.Count == 1);

        await Assert.That(errors[0].Message).IsEqualTo("This needs Write permission on the folder.");
    }

    private sealed class Api : HttpMessageHandler
    {
        public List<string> Requests { get; } = [];

        public HttpStatusCode RestoreStatus { get; set; } = HttpStatusCode.OK;

        protected override Task<HttpResponseMessage> SendAsync(
            HttpRequestMessage request,
            CancellationToken cancellationToken
        )
        {
            var path = request.RequestUri!.AbsolutePath;
            Requests.Add($"{request.Method} {request.RequestUri.PathAndQuery}");

            HttpResponseMessage Ok(HttpContent content) => new(HttpStatusCode.OK) { Content = content };

            var response = (request.Method.Method, path) switch
            {
                ("GET", var p) when p.EndsWith("/Versions") => Ok(
                    JsonContent.Create(
                        new ListResponse<SecretVersionListItem>(
                            2,
                            [
                                new SecretVersionListItem(2, DateTimeOffset.Now, "editor@localhost", true),
                                new SecretVersionListItem(1, DateTimeOffset.Now.AddDays(-1), "editor@localhost", false),
                                // a revoked version, which can't be shown or restored
                                new SecretVersionListItem(0, DateTimeOffset.Now.AddDays(-2), "editor@localhost", false)
                                {
                                    Revocation = new SecretRevocation(DateTimeOffset.Now, "admin@localhost", "leaked"),
                                },
                            ]
                        ),
                        GeneratedJsonContext.Default.ListResponseSecretVersionListItem
                    )
                ),
                ("GET", var p) when p.EndsWith("/Versions/1") => Ok(
                    JsonContent.Create(
                        new GetSecretValueResponse(SecretUid, "Db", "old"),
                        GeneratedJsonContext.Default.GetSecretValueResponse
                    )
                ),
                ("POST", var p) when p.EndsWith("/Restore") => RestoreStatus == HttpStatusCode.OK
                    ? Ok(
                        JsonContent.Create(
                            new RestoreSecretVersionResponse(3),
                            GeneratedJsonContext.Default.RestoreSecretVersionResponse
                        )
                    )
                    : new HttpResponseMessage(RestoreStatus)
                    {
                        Content = JsonContent.Create(
                            new ErrorResponse("This needs Write permission on the folder."),
                            GeneratedJsonContext.Default.ErrorResponse
                        ),
                    },
                _ => new HttpResponseMessage(HttpStatusCode.NotFound),
            };
            return Task.FromResult(response);
        }
    }
}
