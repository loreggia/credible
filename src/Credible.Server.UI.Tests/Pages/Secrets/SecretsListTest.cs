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
    private readonly ListHandler _handler = new();

    public SecretsListTest()
    {
        Context.Services.AddSingleton(new HttpClient(_handler) { BaseAddress = new Uri("https://server/api/v1/") });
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

    [Test]
    public async Task ExpiringAndExpiredValues_ShowABadge()
    {
        var component = Render<SecretsList>(p => p.Add(x => x.FolderUid, Guid.NewGuid()));
        component.WaitForElement("[data-expiring]");

        await Assert.That(component.Find("[data-expiring]").OuterHtml).Contains("Expires in 6 days");
        await Assert.That(component.FindAll("[data-expired]")).Count().IsEqualTo(1);
    }

    [Test]
    public async Task ExpiringSoon_ListsOnlyTheExpiringValues()
    {
        var component = Render<SecretsList>(p => p.Add(x => x.FolderUid, Guid.NewGuid()));
        component.WaitForElement("[data-expiring]");

        component.Find("[data-testid='expiring-only']").Change(true);
        component.WaitForState(() => _handler.Queries.Any(q => q.Contains("ExpiringOnly=True")));

        await Assert.That(_handler.Queries.First()).Contains("ExpiringOnly=False");
    }

    private sealed class ListHandler : HttpMessageHandler
    {
        public List<string> Queries { get; } = [];

        protected override Task<HttpResponseMessage> SendAsync(
            HttpRequestMessage request,
            CancellationToken cancellationToken
        )
        {
            if (request.RequestUri!.AbsolutePath == "/api/v1/Folders/Items")
            {
                Queries.Add(request.RequestUri.Query);
            }

            return Task.FromResult(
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
                                        SecretValueSource.Override,
                                        Expiry: new SecretExpiry(DateTimeOffset.UtcNow.AddDays(5.5), false, true)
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
                                        new SecretFileInfo("cert.pfx", "application/x-pkcs12", 4300),
                                        Expiry: new SecretExpiry(DateTimeOffset.UtcNow.AddDays(-1), true, false)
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
}
