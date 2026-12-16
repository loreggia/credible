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
        await Assert.That(component.Markup).DoesNotContain("Security");
    }

    [Test]
    public async Task ShowsTheAreasTheUserCanRead()
    {
        Context.AddAuthorization().SetAuthorized("user@localhost");
        UsePermissions((PermissionArea.Clients, PermissionLevel.Read), (PermissionArea.Audit, PermissionLevel.Read));

        var component = Render<SideBar>();

        await Assert.That(Links(component)).IsEquivalentTo(["/", "/secrets", "/environments", "/clients", "/audit"]);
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
    public async Task SecurityPages_AreInASection_WithIcons()
    {
        UseAdmin();

        var component = Render<SideBar>();

        await Assert.That(component.Markup).Contains("Security");
        foreach (var href in new[] { "/clients", "/users", "/usergroups", "/roles", "/audit" })
        {
            await Assert.That(component.Find($"a[href='{href}']").QuerySelectorAll("svg")).Count().IsGreaterThan(0);
        }
    }

    private void UseAdmin()
    {
        Context.AddAuthorization().SetAuthorized("admin@localhost");
        UsePermissions(new UserPermissions(true, new Dictionary<PermissionArea, PermissionLevel>()));
    }

    private static List<string> Links(IRenderedComponent<SideBar> component) =>
        component.FindAll("[href]").Select(e => e.GetAttribute("href")!).Distinct().ToList();
}
