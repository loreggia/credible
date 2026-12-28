using System.Net;
using Credible.Server.UI.Resources;
using Credible.Shared.Models;
using Credible.Shared.Models.Roles;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.FluentUI.AspNetCore.Components;
using RolesPage = Credible.Server.UI.Pages.Roles.Roles;

namespace Credible.Server.UI.Tests.Pages.Roles;

public class RolesTest : UiTest
{
    public RolesTest()
    {
        Context.Services.AddSingleton(
            new HttpClient(new ListHandler()) { BaseAddress = new Uri("https://server/api/v1/") }
        );
    }

    [Test]
    public async Task BuiltInRole_ShowsABadgeThatExplainsIt_InsteadOfActions()
    {
        var component = Render<RolesPage>();
        await component.WaitForElementAsync("[data-built-in]");

        var badge = component.Find("[data-built-in]");
        await Assert.That(badge.TextContent).Contains("Built-in");
        await Assert.That(badge.GetAttribute("title")).IsEqualTo(RolesTexts.BuiltInTooltip);
        await Assert.That(badge.QuerySelectorAll("svg")).Count().IsGreaterThan(0);
        // only the other role has actions
        await Assert.That(component.FindAll("[aria-label='Edit']")).Count().IsEqualTo(1);
    }

    [Test]
    public async Task HasASubtitle_WithRoomAboveAndBelow()
    {
        var component = Render<RolesPage>();

        var subtitle = component.Find("[data-testid='page-subtitle']");
        await Assert.That(subtitle.TextContent).Contains("Roles grant access");
        await Assert.That(subtitle.ClassList).Contains(Margin.Top2.Trim());
        await Assert.That(subtitle.ClassList).Contains(Margin.Bottom4.Trim());
    }

    private sealed class ListHandler : HttpMessageHandler
    {
        protected override Task<HttpResponseMessage> SendAsync(
            HttpRequestMessage request,
            CancellationToken cancellationToken
        ) =>
            Task.FromResult(
                request.RequestUri!.AbsolutePath == "/api/v1/Roles"
                    ? new HttpResponseMessage(HttpStatusCode.OK)
                    {
                        Content = JsonContent.Create(
                            new ListResponse<RoleListItem>(
                                2,
                                [
                                    new RoleListItem(Guid.NewGuid(), "Admin", null, true),
                                    new RoleListItem(Guid.NewGuid(), "Auditors", "Read the audit log", false),
                                ]
                            ),
                            GeneratedJsonContext.Default.ListResponseRoleListItem
                        ),
                    }
                    : new HttpResponseMessage(HttpStatusCode.NotFound)
            );
    }
}
