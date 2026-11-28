using System.Net;
using Credible.Server.UI.Pages.Secrets.Components;
using Credible.Shared.Models;
using Credible.Shared.Models.Environments;
using Credible.Shared.Models.Secrets;
using Microsoft.Extensions.DependencyInjection;

namespace Credible.Server.UI.Tests.Pages.Secrets;

public class SecretsListTest : UiTest
{
    public SecretsListTest()
    {
        Context.Services.AddSingleton(
            new HttpClient(new ListHandler()) { BaseAddress = new Uri("https://server/api/v1/") }
        );
    }

    [Test]
    public async Task ShowsWhereEachValueComesFrom()
    {
        var component = Render<SecretsList>(p => p.Add(x => x.FolderUid, Guid.NewGuid()));
        component.WaitForElement("[data-source='override']");

        await Assert.That(component.FindAll("[data-source='override']")).Count().IsEqualTo(1);
        await Assert.That(component.FindAll("[data-source='default']")).Count().IsEqualTo(2);
        await Assert.That(component.FindAll("[data-source='none']")).Count().IsEqualTo(1);
    }

    [Test]
    public async Task FileSecrets_ShowTheirSize_AndCanBeDownloaded()
    {
        var component = Render<SecretsList>(p => p.Add(x => x.FolderUid, Guid.NewGuid()));
        component.WaitForElement("[data-kind='file']");

        await Assert.That(component.Find("[data-kind='file']").TextContent).IsEqualTo("File · 4.2 KB");
        await Assert.That(component.FindAll("[data-kind='value']")).Count().IsEqualTo(3);
        await Assert.That(component.FindAll("[aria-label='Download']")).Count().IsEqualTo(1);
        await Assert.That(component.Markup).Contains("Upload File");
    }

    private sealed class ListHandler : HttpMessageHandler
    {
        protected override Task<HttpResponseMessage> SendAsync(
            HttpRequestMessage request,
            CancellationToken cancellationToken
        ) =>
            Task.FromResult(
                request.RequestUri!.AbsolutePath switch
                {
                    "/api/v1/Secrets" => new HttpResponseMessage(HttpStatusCode.OK)
                    {
                        Content = JsonContent.Create(
                            new ListResponse<SecretListItem>(
                                4,
                                [
                                    new SecretListItem(Guid.NewGuid(), "A", SecretValueSource.Override),
                                    new SecretListItem(Guid.NewGuid(), "B", SecretValueSource.Default),
                                    new SecretListItem(Guid.NewGuid(), "C", SecretValueSource.None),
                                    new SecretListItem(
                                        Guid.NewGuid(),
                                        "D",
                                        SecretValueSource.Default,
                                        SecretKind.File,
                                        new SecretFileInfo("cert.pfx", "application/x-pkcs12", 4300)
                                    ),
                                ]
                            ),
                            GeneratedJsonContext.Default.ListResponseSecretListItem
                        ),
                    },
                    "/api/v1/Environments" => new HttpResponseMessage(HttpStatusCode.OK)
                    {
                        Content = JsonContent.Create(
                            new ListResponse<EnvironmentListItem>(0, []),
                            GeneratedJsonContext.Default.ListResponseEnvironmentListItem
                        ),
                    },
                    _ => new HttpResponseMessage(HttpStatusCode.NotFound),
                }
            );
    }
}
