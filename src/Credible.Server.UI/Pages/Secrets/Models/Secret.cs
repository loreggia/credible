namespace Credible.Server.UI.Pages.Secrets.Models;

public class Secret
{
    public Secret(Guid folderUid)
    {
        FolderUid = folderUid;
    }

    public Guid FolderUid { get; }
    public string? Name { get; set; }
    public Guid? Uid { get; set; }
    public string? Value { get; set; }
}
