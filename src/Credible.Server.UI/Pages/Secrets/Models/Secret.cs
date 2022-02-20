using Microsoft.AspNetCore.Components.Forms;

namespace Credible.Server.UI.Pages.Secrets.Models;

public class Secret
{
    public Secret(Guid folderUid)
    {
        FolderUid = folderUid;
    }

    public List<SecretFile> Files { get; set; } = new();
    public Guid FolderUid { get; }
    public string? Name { get; set; }
    public Guid? Uid { get; set; }
    public string? Value { get; set; }
}

public class SecretFile
{
    public SecretFile(IBrowserFile fileUpload)
    {
        FileUpload = fileUpload;
        Name = fileUpload.Name;
        Size = fileUpload.Size;
    }

    public SecretFile(Guid uid, string name, long size)
    {
        Uid = uid;
        Name = name;
        Size = size;
    }

    public IBrowserFile? FileUpload { get; }
    public string Name { get; }
    public long Size { get; }
    public Guid? Uid { get; }
}
