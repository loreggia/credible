using System.Net;
using System.Net.Http.Json;
using Credible.Shared.Models;
using Credible.Shared.Models.Permissions;
using Credible.Shared.Models.Transforms;
using Microsoft.Extensions.DependencyInjection;
using TransformsPage = Credible.Server.UI.Pages.Transforms.Transforms;

namespace Credible.Server.UI.Tests.Pages.Transforms;

public class TransformsTest : UiTest
{
    public TransformsTest()
    {
        var api = new ListHandler();
        Context.Services.AddSingleton(new HttpClient(api) { BaseAddress = new Uri("https://server/api/v1/") });
    }

    [Test]
    public async Task Write_ShowsTheButtonsThatChangeTransforms()
    {
        UsePermissions((PermissionArea.Transforms, PermissionLevel.Write));

        var component = Render<TransformsPage>();
        component.WaitForElement("[aria-label='Edit']");

        await Assert.That(component.Markup).Contains("Create Transform");
        await Assert.That(component.FindAll("[aria-label='Delete']")).Count().IsEqualTo(1);
        await Assert.That(component.FindAll("[aria-label='View']")).IsEmpty();
    }

    [Test]
    public async Task Read_OnlyShowsView()
    {
        UsePermissions((PermissionArea.Transforms, PermissionLevel.Read));

        var component = Render<TransformsPage>();
        component.WaitForElement("[aria-label='View']");

        await Assert.That(component.Markup).DoesNotContain("Create Transform");
        await Assert.That(component.FindAll("[aria-label='Edit']")).IsEmpty();
        await Assert.That(component.FindAll("[aria-label='Delete']")).IsEmpty();
    }

    [Test]
    public async Task NoAccess_ShowsAMessageInsteadOfTheList()
    {
        UsePermissions((PermissionArea.Clients, PermissionLevel.Write));

        var component = Render<TransformsPage>();

        await Assert.That(component.Markup).Contains("You don't have access to this page.");
        await Assert.That(component.FindAll("[aria-label='Search']")).IsEmpty();
    }

    private sealed class ListHandler : HttpMessageHandler
    {
        protected override Task<HttpResponseMessage> SendAsync(
            HttpRequestMessage request,
            CancellationToken cancellationToken
        ) =>
            Task.FromResult(
                request.RequestUri!.AbsolutePath == "/api/v1/Transforms"
                    ? new HttpResponseMessage(HttpStatusCode.OK)
                    {
                        Content = JsonContent.Create(
                            new ListResponse<TransformListItem>(1, [new TransformListItem(Guid.NewGuid(), "Config")]),
                            GeneratedJsonContext.Default.ListResponseTransformListItem
                        ),
                    }
                    : new HttpResponseMessage(HttpStatusCode.NotFound)
            );
    }
}
