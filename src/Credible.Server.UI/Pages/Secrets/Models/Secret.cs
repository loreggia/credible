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

    [Required(
        ErrorMessageResourceType = typeof(ValidationTexts),
        ErrorMessageResourceName = nameof(ValidationTexts.NameRequired)
    )]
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
    /// When the default value expires.
    /// </summary>
    public SecretExpiryDate Expiry { get; } = new();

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

    /// <summary>
    /// When the value for the environment expires.
    /// </summary>
    public SecretExpiryDate Expiry { get; } = new();
}

/// <summary>
/// The day a value expires on, picked as a date: the value expires at the start of that day, in the browser's time
/// zone.
/// </summary>
public class SecretExpiryDate
{
    /// <summary>
    /// The saved expiry, or null if the value doesn't expire or isn't saved.
    /// </summary>
    public SecretExpiry? Saved { get; private set; }

    /// <summary>
    /// The day the value expires on, or null if it doesn't expire.
    /// </summary>
    public DateOnly? Date { get; set; }

    /// <summary>
    /// Sets the saved expiry and its date.
    /// </summary>
    /// <param name="saved">The saved expiry, or null.</param>
    public void Load(SecretExpiry? saved)
    {
        Saved = saved;
        Date = saved == null ? null : DateOnly.FromDateTime(saved.ExpiresAt.LocalDateTime);
    }

    /// <summary>
    /// When the value expires, for saving: the saved time if the date wasn't changed (it may have been set to the
    /// minute through the API), else the start of the date.
    /// </summary>
    public DateTimeOffset? ToExpiresAt()
    {
        if (Date is not { } date)
        {
            return null;
        }

        if (Saved != null && DateOnly.FromDateTime(Saved.ExpiresAt.LocalDateTime) == date)
        {
            return Saved.ExpiresAt;
        }

        return new DateTimeOffset(date.ToDateTime(TimeOnly.MinValue, DateTimeKind.Local));
    }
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
