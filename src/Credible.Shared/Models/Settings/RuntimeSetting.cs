using Credible.Shared.Transport;

namespace Credible.Shared.Models.Settings;

/// <summary>
/// What kind of value a runtime setting holds, which decides how the UI edits it and how the server parses it.
/// </summary>
public enum RuntimeSettingType
{
    /// <summary>
    /// <c>true</c> or <c>false</c>.
    /// </summary>
    Boolean,

    /// <summary>
    /// A whole number.
    /// </summary>
    Integer,

    /// <summary>
    /// Any text.
    /// </summary>
    Text,

    /// <summary>
    /// A time span, e.g. <c>00:00:10</c> for 10 seconds.
    /// </summary>
    Duration,

    /// <summary>
    /// One of the setting's <see cref="RuntimeSetting.Choices"/>.
    /// </summary>
    Choice,

    /// <summary>
    /// A size in bytes, a whole number, e.g. <c>5242880</c> for 5 MB.
    /// </summary>
    ByteSize,

    /// <summary>
    /// One of the setting's <see cref="RuntimeSetting.Choices"/>, the tags of <see cref="Languages.All"/>.
    /// </summary>
    Language,
}

/// <summary>
/// Where the value of a runtime setting comes from, in order of precedence: a later one wins.
/// </summary>
public enum RuntimeSettingSource
{
    /// <summary>
    /// The built-in default: the setting isn't configured anywhere.
    /// </summary>
    Default,

    /// <summary>
    /// The configuration files, e.g. <c>appsettings.json</c>.
    /// </summary>
    File,

    /// <summary>
    /// The database: an administrator changed it at runtime.
    /// </summary>
    Database,

    /// <summary>
    /// Environment variables or the command line. These win over the database, so the setting can't be changed at
    /// runtime.
    /// </summary>
    Environment,
}

/// <summary>
/// The value another setting must have for a runtime setting to apply, e.g. the SendGrid settings only when the email
/// provider is SendGrid.
/// </summary>
/// <param name="Key">The other setting's <see cref="RuntimeSetting.Key"/>.</param>
/// <param name="Value">The value it must have, ignoring case.</param>
public sealed record RuntimeSettingCondition(string Key, string Value);

/// <summary>
/// A setting that administrators can change at runtime, with its current value.
/// </summary>
/// <param name="Key">The configuration path, e.g. <c>Credible:Authentication:AllowRegistration</c>.</param>
/// <param name="Group">The section it's shown in, e.g. <c>Email</c>.</param>
/// <param name="Name">The display name.</param>
/// <param name="Description">What it does.</param>
/// <param name="Type">The kind of value.</param>
public sealed record RuntimeSetting(string Key, string Group, string Name, string Description, RuntimeSettingType Type)
{
    /// <summary>
    /// The values a <see cref="RuntimeSettingType.Choice"/> or <see cref="RuntimeSettingType.Language"/> can have; empty for the other types.
    /// </summary>
    public IReadOnlyList<string> Choices { get; init; } = [];

    /// <summary>
    /// When it applies, e.g. only for one email provider; null if it always does. The UI hides it while it doesn't.
    /// </summary>
    public RuntimeSettingCondition? AppliesWhen { get; init; }

    /// <summary>
    /// The value it has without a database value: from the configuration files, or the built-in default. Resetting
    /// the setting goes back to it. Null for a sensitive setting.
    /// </summary>
    public string? DefaultValue { get; init; }

    /// <summary>
    /// Whether it has a value at all; for a sensitive setting, whose <see cref="Value"/> isn't returned.
    /// </summary>
    public bool HasValue { get; init; }

    /// <summary>
    /// Whether the value is secret, e.g. an API key: it's stored encrypted, left out of the audit log and never
    /// returned.
    /// </summary>
    public bool IsSensitive { get; init; }

    /// <summary>
    /// Whether it's set by an environment variable or the command line, which win over the database, so it can't be
    /// changed here.
    /// </summary>
    public bool IsLocked => Source == RuntimeSettingSource.Environment;

    /// <summary>
    /// Whether a change takes effect only after the server is restarted.
    /// </summary>
    public bool RequiresRestart { get; init; }

    /// <summary>
    /// Where the current value comes from.
    /// </summary>
    public RuntimeSettingSource Source { get; init; }

    /// <summary>
    /// The current value, as in the configuration (e.g. <c>true</c>, <c>00:00:10</c>); null if it has none or is
    /// sensitive.
    /// </summary>
    public string? Value { get; init; }
}

/// <summary>
/// The runtime settings, in the order they're shown.
/// </summary>
/// <param name="Settings">The settings.</param>
public sealed record RuntimeSettingsResponse(IReadOnlyList<RuntimeSetting> Settings);

/// <summary>
/// Changes runtime settings. The changes are validated together, and saved only if all of them are valid.
/// </summary>
/// <param name="Changes">The changes.</param>
public sealed record UpdateRuntimeSettingsRequest(IReadOnlyList<RuntimeSettingChange> Changes);

/// <summary>
/// A new value for a runtime setting.
/// </summary>
/// <param name="Key">The setting's <see cref="RuntimeSetting.Key"/>.</param>
/// <param name="Value">The new value, as in the configuration; null resets the setting to its
/// <see cref="RuntimeSetting.DefaultValue"/>.</param>
public sealed record RuntimeSettingChange(string Key, [property: Sensitive] string? Value);
