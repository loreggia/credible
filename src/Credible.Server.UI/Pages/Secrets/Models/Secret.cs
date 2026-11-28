using System.ComponentModel.DataAnnotations;
using Credible.Shared.Models.Secrets;

namespace Credible.Server.UI.Pages.Secrets.Models;

public class Secret
{
    public Secret(Guid folderUid, SecretKind kind = SecretKind.Value)
    {
        FolderUid = folderUid;
        Kind = kind;
    }

    /// <summary>
    /// The default file of a file secret.
    /// </summary>
    public SecretFileValue File { get; } = new();

    /// <summary>
    /// A file secret's file in the list's environment.
    /// </summary>
    public SecretFileInfo? ListFile { get; set; }

    public Guid FolderUid { get; }

    public SecretKind Kind { get; set; }

    [Required]
    public string? Name { get; set; }

    /// <summary>
    /// The values overridden per environment.
    /// </summary>
    public List<SecretOverride> Overrides { get; } = [];

    public Guid? Uid { get; set; }

    /// <summary>
    /// The default value of a value secret.
    /// </summary>
    public string? Value { get; set; }

    /// <summary>
    /// The version of the saved default value, or null if none is saved.
    /// </summary>
    public int? Version { get; set; }

    /// <summary>
    /// The saved default value's revocation, or null if it isn't revoked.
    /// </summary>
    public SecretRevocation? Revocation { get; set; }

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

    /// <summary>
    /// The file for the environment, for a file secret.
    /// </summary>
    public SecretFileValue File { get; } = new();

    /// <summary>
    /// The value for the environment, for a value secret.
    /// </summary>
    public string? Value { get; set; }

    /// <summary>
    /// The version of the saved override, or null if it isn't saved yet.
    /// </summary>
    public int? Version { get; set; }

    /// <summary>
    /// The saved override's revocation, or null if it isn't revoked.
    /// </summary>
    public SecretRevocation? Revocation { get; set; }
}

/// <summary>
/// A file of a file secret: the saved one, and a new one that replaces it when the secret is saved.
/// </summary>
public class SecretFileValue
{
    /// <summary>
    /// The file that's saved, or null for none.
    /// </summary>
    public SecretFileInfo? Saved { get; set; }

    /// <summary>
    /// The file that's uploaded when the secret is saved, or null to keep <see cref="Saved"/>.
    /// </summary>
    public SecretFileUpload? Upload { get; set; }

    public bool IsEmpty => Saved == null && Upload == null;

    public string? FileName => Upload?.Name ?? Saved?.FileName;

    public long? Size => Upload?.Content.Length ?? Saved?.Size;
}

/// <summary>
/// A chosen file, read into memory when it's chosen.
/// </summary>
/// <param name="Name">The file's name.</param>
/// <param name="ContentType">The file's media type.</param>
/// <param name="Content">The file's content.</param>
public sealed record SecretFileUpload(string Name, string ContentType, byte[] Content);
