using Credible.CLI.Commands;
using Credible.Shared.Models.Folders;
using Credible.Shared.Models.Permissions;

namespace Credible.CLI.Tests.Commands;

public class FolderPathsTests
{
    private static readonly FolderListItem Root = Folder("Root", null);
    private static readonly FolderListItem Child = Folder("Child", Root);
    private static readonly FolderListItem GrandChild = Folder("Grand", Child);
    private static readonly FolderListItem Other = Folder("apps", null);

    [Test]
    public async Task All_AreFullPathsSortedIgnoringCase()
    {
        var paths = new FolderPaths([GrandChild, Root, Other, Child]);

        await Assert
            .That(string.Join(", ", paths.All.Select(p => p.Path)))
            .IsEqualTo("apps, Root, Root/Child, Root/Child/Grand");
    }

    [Test]
    public async Task UnreadableParent_IsShownAsPlaceholder()
    {
        // the client can read Grand (granted directly) but not its parents
        var paths = new FolderPaths([GrandChild]);

        await Assert.That(paths.GetPath(GrandChild.Uid)).IsEqualTo($"{FolderPaths.UnknownParent}/Grand");
    }

    [Test]
    [Arguments("root/child")]
    [Arguments("/Root/Child/")]
    public async Task Find_IgnoresCaseAndSlashes(string path)
    {
        var paths = new FolderPaths([Root, Child, GrandChild]);

        await Assert.That(paths.Find(path)).IsEqualTo(Child.Uid);
    }

    [Test]
    public async Task Find_Unknown_IsNull()
    {
        var paths = new FolderPaths([Root, Child]);

        await Assert.That(paths.Find("Root/Missing")).IsNull();
    }

    private static FolderListItem Folder(string name, FolderListItem? parent) =>
        new(Guid.NewGuid(), name, parent?.Uid, null, 0, PermissionLevel.Read);
}
