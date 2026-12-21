using System.Net;
using Credible.Server.UI.Components;
using Credible.Shared.Models;
using Credible.Shared.Models.Environments;
using Credible.Shared.Models.Permissions;
using Microsoft.Extensions.DependencyInjection;
using EnvironmentsPage = Credible.Server.UI.Pages.Environments.Environments;

namespace Credible.Server.UI.Tests.Pages.Environments;

public class EnvironmentsTest : UiTest
{
    public EnvironmentsTest()
    {
        Context.Services.AddSingleton(
            new HttpClient(new ListHandler()) { BaseAddress = new Uri("https://server/api/v1/") }
        );
    }

    [Test]
    public async Task Write_ShowsTheButtonsThatChangeEnvironments()
    {
        UsePermissions((PermissionArea.Environments, PermissionLevel.Write));

        var component = Render<EnvironmentsPage>();
        await component.WaitForElementAsync("[aria-label='Edit']");

        await Assert.That(component.Markup).Contains("Create Environment");
        await Assert.That(FindMenuItems(component, "Delete")).Count().IsEqualTo(2);
    }

    [Test]
    public async Task Create_OpensASidePanel_WithACreateButton()
    {
        var component = Render<EnvironmentsPage>();
        await component.WaitForElementAsync("[aria-label='Edit']");

        _ = component
            .FindAll("fluent-button")
            .Single(b => b.TextContent.Trim() == "Create Environment")
            .ClickAsync(new());
        await Providers.WaitForElementAsync("form");

        await Assert.That(Providers.FindAll("fluent-drawer form")).Count().IsEqualTo(1);
        await Assert
            .That(Providers.FindAll("fluent-button[type='submit']").Single().TextContent.Trim())
            .IsEqualTo("Create");
    }

    [Test]
    public async Task WithoutWrite_ListsTheEnvironmentsReadOnly()
    {
        UsePermissions();

        var component = Render<EnvironmentsPage>();
        await component.WaitForStateAsync(() => component.Markup.Contains("production"));

        await Assert.That(component.Markup).Contains("staging");
        await Assert.That(component.Markup).DoesNotContain("Create Environment");
        await Assert.That(component.FindAll("[aria-label='Edit']")).IsEmpty();
        await Assert.That(component.FindAll("[aria-label='Delete']")).IsEmpty();
    }

    [Test]
    public async Task Selection_OffersTheDefaultAndEachEnvironment()
    {
        var component = Render<EnvironmentSelection>();
        await component.WaitForStateAsync(() => component.Markup.Contains("production"));

        await Assert.That(component.Markup).Contains(EnvironmentSelection.DefaultText);
        await Assert.That(component.Markup).Contains("staging");
    }

    private sealed class ListHandler : HttpMessageHandler
    {
        protected override Task<HttpResponseMessage> SendAsync(
            HttpRequestMessage request,
            CancellationToken cancellationToken
        ) =>
            Task.FromResult(
                request.RequestUri!.AbsolutePath == "/api/v1/Environments"
                    ? new HttpResponseMessage(HttpStatusCode.OK)
                    {
                        Content = JsonContent.Create(
                            new ListResponse<EnvironmentListItem>(
                                2,
                                [
                                    new EnvironmentListItem(Guid.NewGuid(), "staging", null, 1),
                                    new EnvironmentListItem(Guid.NewGuid(), "production", "Live", 2),
                                ]
                            ),
                            GeneratedJsonContext.Default.ListResponseEnvironmentListItem
                        ),
                    }
                    : new HttpResponseMessage(HttpStatusCode.NotFound)
            );
    }
}
