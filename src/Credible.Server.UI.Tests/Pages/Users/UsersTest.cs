using System.Net;
using Credible.Shared.Models;
using Credible.Shared.Models.Roles;
using Credible.Shared.Models.UserGroups;
using Credible.Shared.Models.Users;
using Microsoft.Extensions.DependencyInjection;
using UsersPage = Credible.Server.UI.Pages.Users.Users;

namespace Credible.Server.UI.Tests.Pages.Users;

public class UsersTest : UiTest
{
    public UsersTest()
    {
        Context.Services.AddSingleton(
            new HttpClient(new ListHandler()) { BaseAddress = new Uri("https://server/api/v1/") }
        );
    }

    [Test]
    public async Task Administrators_HaveABadgeNextToTheirEmail()
    {
        var component = Render<UsersPage>();
        await component.WaitForStateAsync(() => component.Markup.Contains("bob@example.com"));

        var badge = component.FindAll("fluent-badge").Single();
        await Assert.That(badge.TextContent.Trim()).IsEqualTo("Administrator");
        await Assert.That(badge.ParentElement!.TextContent).Contains("alice@example.com");
    }

    [Test]
    public async Task AdministratorSwitch_SaysWhatItGives()
    {
        var component = Render<UsersPage>();
        await component.WaitForStateAsync(() => component.Markup.Contains("bob@example.com"));

        _ = component.FindAll("fluent-button").Single(b => b.TextContent.Trim() == "Create user").ClickAsync(new());
        await Providers.WaitForElementAsync("fluent-switch");

        await Assert
            .That(Providers.Find("fluent-switch").Closest("fluent-field")!.TextContent)
            .Contains("Gives the built-in Admin role: full access to everything.");
    }

    private sealed class ListHandler : HttpMessageHandler
    {
        protected override Task<HttpResponseMessage> SendAsync(
            HttpRequestMessage request,
            CancellationToken cancellationToken
        )
        {
            var json = GeneratedJsonContext.Default;
            HttpContent? content = request.RequestUri!.AbsolutePath switch
            {
                "/api/v1/Users" => JsonContent.Create(
                    new ListResponse<UserListItem>(
                        2,
                        [
                            new UserListItem(Guid.NewGuid(), "alice@example.com", true),
                            new UserListItem(Guid.NewGuid(), "bob@example.com", false),
                        ]
                    ),
                    json.ListResponseUserListItem
                ),
                "/api/v1/Roles" => JsonContent.Create(
                    new ListResponse<RoleListItem>(0, []),
                    json.ListResponseRoleListItem
                ),
                "/api/v1/UserGroups" => JsonContent.Create(
                    new ListResponse<UserGroupListItem>(0, []),
                    json.ListResponseUserGroupListItem
                ),
                _ => null,
            };
            return Task.FromResult(
                new HttpResponseMessage(content == null ? HttpStatusCode.NotFound : HttpStatusCode.OK)
                {
                    Content = content,
                }
            );
        }
    }
}
