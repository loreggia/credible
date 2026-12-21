using Credible.Server.UI.Components;
using Credible.Server.UI.Utilities;
using Credible.Shared.Models.Permissions;

namespace Credible.Server.UI.Tests.Components;

public class SideBarTest : UiTest
{
    [Test]
    public async Task SignedOut_ShowsOnlyHome()
    {
        Context.AddAuthorization();

        var component = Render<SideBar>();

        await Assert.That(Links(component)).IsEquivalentTo(["/"]);
    }

    [Test]
    public async Task NoRoles_ShowsHomeSecretsAndEnvironments()
    {
        Context.AddAuthorization().SetAuthorized("user@localhost");
        UsePermissions();

        var component = Render<SideBar>();

        await Assert.That(Links(component)).IsEquivalentTo(["/", "/secrets", "/environments"]);
        await Assert.That(Headings(component)).IsEquivalentTo(["General"]);
    }

    [Test]
    public async Task ShowsTheAreasTheUserCanRead()
    {
        Context.AddAuthorization().SetAuthorized("user@localhost");
        UsePermissions((PermissionArea.Clients, PermissionLevel.Read), (PermissionArea.Audit, PermissionLevel.Read));

        var component = Render<SideBar>();

        await Assert.That(Links(component)).IsEquivalentTo(["/", "/secrets", "/environments", "/clients", "/audit"]);
        await Assert.That(Headings(component)).IsEquivalentTo(["General", "Access", "Administration"]);
    }

    [Test]
    public async Task OnlyAudit_ShowsAdministrationWithoutAccess()
    {
        Context.AddAuthorization().SetAuthorized("user@localhost");
        UsePermissions((PermissionArea.Audit, PermissionLevel.Read));

        var component = Render<SideBar>();

        await Assert.That(Headings(component)).IsEquivalentTo(["General", "Administration"]);
    }

    [Test]
    public async Task SignedOut_ShowsNoHeadings()
    {
        Context.AddAuthorization();

        var component = Render<SideBar>();

        await Assert.That(Headings(component)).IsEmpty();
    }

    [Test]
    public async Task Admin_ShowsEverythingAndRoles()
    {
        Context.AddAuthorization().SetAuthorized("admin@localhost");
        UsePermissions(new UserPermissions(true, new Dictionary<PermissionArea, PermissionLevel>()));

        var component = Render<SideBar>();

        await Assert
            .That(Links(component))
            .IsEquivalentTo([
                "/",
                "/secrets",
                "/environments",
                "/clients",
                "/users",
                "/usergroups",
                "/roles",
                "/audit",
                "/settings",
            ]);
    }

    [Test]
    public async Task Admin_HasAHeadingForEveryGroup_AndIcons()
    {
        UseAdmin();

        var component = Render<SideBar>();

        await Assert.That(Headings(component)).IsEquivalentTo(["General", "Access", "Administration"]);
        await Assert.That(component.FindAll(".fluent-divider, fluent-divider, hr")).IsEmpty();
        foreach (var href in new[] { "/clients", "/users", "/usergroups", "/roles", "/audit", "/settings" })
        {
            await Assert.That(component.Find($"a[href='{href}']").QuerySelectorAll("svg")).Count().IsGreaterThan(0);
        }
    }

    private void UseAdmin()
    {
        Context.AddAuthorization().SetAuthorized("admin@localhost");
        UsePermissions(new UserPermissions(true, new Dictionary<PermissionArea, PermissionLevel>()));
    }

    private static List<string> Headings(IRenderedComponent<SideBar> component) =>
        component.FindAll(".fluent-navsectionheader").Select(e => e.TextContent.Trim()).ToList();

    private static List<string> Links(IRenderedComponent<SideBar> component) =>
        component.FindAll("[href]").Select(e => e.GetAttribute("href")!).Distinct().ToList();
}
