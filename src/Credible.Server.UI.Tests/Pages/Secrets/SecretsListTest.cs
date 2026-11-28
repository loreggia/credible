using System.Net;
using Credible.Server.UI.Pages.Secrets.Components;
using Credible.Shared.Models;
using Credible.Shared.Models.Environments;
using Credible.Shared.Models.Folders;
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

    [Test]
    public async Task Transforms_AreListedWithTheSecrets_WithoutAValue()
    {
        var component = Render<SecretsList>(p => p.Add(x => x.FolderUid, Guid.NewGuid()));
        component.WaitForElement("[data-kind='transform']");

        await Assert.That(component.FindAll("[data-kind='transform']")).Count().IsEqualTo(1);
        // the four secrets have a value badge, the transform doesn't
        await Assert.That(component.FindAll("[data-source]")).Count().IsEqualTo(4);
        await Assert.That(component.Markup).Contains("Create Transform");
    }

    [Test]
    public async Task RevokedValues_ShowABadge_AndCanBeUnrevoked_OthersRevoked()
    {
        var component = Render<SecretsList>(p => p.Add(x => x.FolderUid, Guid.NewGuid()));
        component.WaitForElement("[data-revoked]");

        await Assert.That(component.FindAll("[data-revoked]")).Count().IsEqualTo(1);
        await Assert.That(component.FindAll("[aria-label='Undo revocation']")).Count().IsEqualTo(1);
        // A and D have a value; C has none, and E is a transform
        await Assert.That(component.FindAll("[aria-label='Revoke']")).Count().IsEqualTo(2);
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
                    "/api/v1/Folders/Items" => new HttpResponseMessage(HttpStatusCode.OK)
                    {
                        Content = JsonContent.Create(
                            new ListResponse<FolderItem>(
                                5,
                                [
                                    new FolderItem(
                                        Guid.NewGuid(),
                                        "A",
                                        FolderItemType.Value,
                                        SecretValueSource.Override
                                    ),
                                    new FolderItem(
                                        Guid.NewGuid(),
                                        "B",
                                        FolderItemType.Value,
                                        SecretValueSource.Default,
                                        IsRevoked: true
                                    ),
                                    new FolderItem(Guid.NewGuid(), "C", FolderItemType.Value, SecretValueSource.None),
                                    new FolderItem(
                                        Guid.NewGuid(),
                                        "D",
                                        FolderItemType.File,
                                        SecretValueSource.Default,
                                        new SecretFileInfo("cert.pfx", "application/x-pkcs12", 4300)
                                    ),
                                    new FolderItem(Guid.NewGuid(), "E", FolderItemType.Transform),
                                ]
                            ),
                            GeneratedJsonContext.Default.ListResponseFolderItem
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
