using Credible.Server.UI.Pages.Secrets.Components;
using Credible.Server.UI.Pages.Secrets.Models;

namespace Credible.Server.UI.Tests.Pages.Secrets;

public class FolderBreadcrumbTest : UiTest
{
    [Test]
    public async Task ShowsTheParents_FromTheTop_AndTheFolderAsHeading()
    {
        var component = Render<FolderBreadcrumb>(p => p.Add(x => x.Folder, CreatePath().Sub));

        var parents = component.FindAll("[data-parent]").Select(b => b.TextContent.Trim());
        await Assert.That(string.Join(" / ", parents)).IsEqualTo("Test 2 / Middle");
        await Assert.That(component.Find("[data-testid='folder-name']").TextContent.Trim()).IsEqualTo("Sub");
        await Assert.That(component.Find("nav").GetAttribute("aria-label")).IsEqualTo("Folder path");
    }

    [Test]
    public async Task Parents_AreCompactButtons_WithTheirFullNameAsTooltip()
    {
        var component = Render<FolderBreadcrumb>(p => p.Add(x => x.Folder, CreatePath().Sub));

        var parent = component.Find("[data-parent='Test 2']");
        await Assert.That(parent.ClassList).Contains("folder-breadcrumb-parent");
        await Assert.That(parent.GetAttribute("title")).IsEqualTo("Test 2");
        await Assert.That(component.FindAll(".folder-breadcrumb-separator").Count).IsEqualTo(2);
        await Assert
            .That(component.Find("[data-testid='folder-name']").ClassList)
            .Contains("folder-breadcrumb-current");
    }

    [Test]
    public async Task ClickingAParent_SelectsIt()
    {
        var (top, sub) = CreatePath();
        Guid? selected = null;
        var component = Render<FolderBreadcrumb>(p =>
            p.Add(x => x.Folder, sub).Add(x => x.OnSelect, uid => selected = uid)
        );

        await component.Find("[data-parent='Test 2']").ClickAsync(new());

        await Assert.That(selected).IsEqualTo(top.Uid);
    }

    [Test]
    public async Task TopLevelFolder_ShowsOnlyItsName()
    {
        var component = Render<FolderBreadcrumb>(p => p.Add(x => x.Folder, CreatePath().Top));

        await Assert.That(component.FindAll("[data-parent]")).IsEmpty();
        await Assert.That(component.Find("[data-testid='folder-name']").TextContent.Trim()).IsEqualTo("Test 2");
    }

    [Test]
    public async Task WithoutAFolder_RendersNothing()
    {
        var component = Render<FolderBreadcrumb>();

        await Assert.That(component.Markup.Trim()).IsEmpty();
    }

    private static (Folder Top, Folder Sub) CreatePath()
    {
        var top = new Folder { Uid = Guid.NewGuid(), Name = "Test 2" };
        var middle = new Folder
        {
            Uid = Guid.NewGuid(),
            Name = "Middle",
            Parent = top,
        };
        var sub = new Folder
        {
            Uid = Guid.NewGuid(),
            Name = "Sub",
            Parent = middle,
        };
        return (top, sub);
    }
}
