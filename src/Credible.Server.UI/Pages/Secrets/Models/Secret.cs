using System.ComponentModel.DataAnnotations;
using Microsoft.AspNetCore.Components.Forms;

namespace Credible.Server.UI.Pages.Secrets.Models;

public class Secret
{
    public Secret(Guid folderUid)
    {
        FolderUid = folderUid;
    }

    public Secret(Guid? uid, Guid folderUid, string name, string? value, IEnumerable<SecretFile> files)
    {
        Uid = uid;
        FolderUid = folderUid;
        Name = name;
        Value = value;

        Files.AddRange(files);
    }

    public List<SecretFile> Files { get; } = [];
    public Guid FolderUid { get; }

    [Required]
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
        ContentType = fileUpload.ContentType;
    }

    public SecretFile(Guid uid, string name, string contentType, DateTimeOffset uploadDate)
    {
        Uid = uid;
        Name = name;
        ContentType = contentType;
        UploadDate = uploadDate;
    }

    public string ContentType { get; }
    public IBrowserFile? FileUpload { get; }
    public string Name { get; }
    public Guid? Uid { get; }
    public DateTimeOffset? UploadDate { get; }
}
