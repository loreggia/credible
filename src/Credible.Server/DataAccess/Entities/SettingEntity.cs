namespace Credible.Server.DataAccess.Entities;

/// <summary>
/// A configuration value changed by an administrator at runtime, read by
/// <see cref="Infrastructure.Configuration.DatabaseConfigurationProvider"/>. Only the settings in
/// <see cref="Features.Settings.RuntimeSettingCatalog"/> are stored here.
/// </summary>
public class SettingEntity : Entity
{
    public const int MaxKeyLength = 200;
    public const int MaxValueLength = 4000;

    /// <summary>
    /// The configuration path, e.g. <c>Credible:Authentication:AllowRegistration</c>; unique.
    /// </summary>
    [MaxLength(MaxKeyLength)]
    public string Key { get; set; } = null!;

    /// <summary>
    /// The value of a sensitive setting; null for the others. It's a column of its own so it's left out of the audit
    /// log. Like the secrets, it isn't encrypted: anyone who can read the database can read it.
    /// </summary>
    [ExcludeFromAudit]
    [MaxLength(MaxValueLength)]
    public string? SensitiveValue { get; set; }

    /// <summary>
    /// The value of a setting that isn't sensitive; null for the sensitive ones, which use
    /// <see cref="SensitiveValue"/>.
    /// </summary>
    [MaxLength(MaxValueLength)]
    public string? Value { get; set; }
}
