using System.ComponentModel.DataAnnotations;
using Credible.Shared.Models.Secrets;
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

    /// <summary>
    /// The values overridden per environment.
    /// </summary>
    public List<SecretOverride> Overrides { get; } = [];
    public Guid FolderUid { get; }

    [Required]
    public string? Name { get; set; }
    public Guid? Uid { get; set; }
    public string? Value { get; set; }

    /// <summary>
    /// Where the value comes from in the list's environment.
    /// </summary>
    public SecretValueSource ValueSource { get; set; }
}

/// <summary>
/// The value of a secret overridden for an environment.
/// </summary>
public class SecretOverride
{
    public SecretOverride(Guid environmentUid, string environmentName, string? value)
    {
        EnvironmentUid = environmentUid;
        EnvironmentName = environmentName;
        Value = value;
    }

    public Guid EnvironmentUid { get; }

    public string EnvironmentName { get; }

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
