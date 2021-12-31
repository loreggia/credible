namespace Credible.Server.UI.Pages.Components.FolderTreeView;

public class Folder
{
    public Folder(Guid? uid, string name, Guid? parentUid)
    {
        Uid = uid;
        Name = name;
        ParentUid = parentUid;
        Children = new HashSet<Folder>();
    }

    public HashSet<Folder> Children { get; }
    public string? Icon { get; set; }
    public bool IsExpanded { get; set; }
    public bool IsSelected { get; set; }
    public int ItemCount { get; set; }
    public string Name { get; set; }
    public Guid? ParentUid { get; }
    public Guid? Uid { get; set; }
}
