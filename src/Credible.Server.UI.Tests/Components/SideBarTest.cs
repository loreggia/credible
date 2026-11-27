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
        UsePermissions((PermissionArea.Transforms, PermissionLevel.Read), (PermissionArea.Audit, PermissionLevel.Read));

        var component = Render<SideBar>();

        await Assert.That(Links(component)).IsEquivalentTo(["/", "/secrets", "/environments", "/transforms", "/audit"]);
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
                "/transforms",
                "/clients",
                "/users",
                "/usergroups",
                "/roles",
                "/audit",
            ]);
    }

    private static List<string> Links(IRenderedComponent<SideBar> component) =>
        component.FindAll("[href]").Select(e => e.GetAttribute("href")!).Distinct().ToList();
}
