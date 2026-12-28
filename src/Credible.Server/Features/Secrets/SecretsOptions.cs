using Credible.Server.Resources;

namespace Credible.Server.Features.Secrets;

public class SecretsOptions
{
    public const string Section = "Credible:Secrets";

    /// <summary>
    /// The largest file a file secret can hold, per environment, in bytes. 5 MiB by default.
    /// </summary>
    [Range(
        1,
        long.MaxValue,
        ErrorMessageResourceType = typeof(SettingsTexts),
        ErrorMessageResourceName = nameof(SettingsTexts.MaxFileSizeInvalid)
    )]
    public long MaxFileSize { get; set; } = 1024 * 1024 * 5;

    /// <summary>
    /// How many versions are kept of a secret's default value and of each override, the current one included; 0 keeps
    /// all. Older ones are removed by <see cref="Jobs.SecretVersionCleanupJob"/>. 20 by default.
    /// </summary>
    [Range(
        0,
        int.MaxValue,
        ErrorMessageResourceType = typeof(SettingsTexts),
        ErrorMessageResourceName = nameof(SettingsTexts.MaxVersionsInvalid)
    )]
    public int MaxVersions { get; set; } = 20;

    /// <summary>
    /// Whether expired values are refused like revoked ones (410 Gone). Off by default: expired values are still
    /// served, with a warning.
    /// </summary>
    public bool BlockExpired { get; set; }

    /// <summary>
    /// How many days before a value expires it's shown as expiring and a mail is sent. 14 by default.
    /// </summary>
    [Range(
        0,
        3650,
        ErrorMessageResourceType = typeof(SettingsTexts),
        ErrorMessageResourceName = nameof(SettingsTexts.ExpiryWarningDaysInvalid)
    )]
    public int ExpiryWarningDays { get; set; } = 14;

    /// <summary>
    /// Where the expiry mails go. If empty (the default), they go to the users with Write on the secret's folder.
    /// </summary>
    public string[] ExpiryNotificationRecipients { get; set; } = [];
}
