using System.Globalization;
using System.Numerics;
using System.Reflection;
using Credible.Server.Features.Secrets;
using Credible.Server.Infrastructure.Email;
using Credible.Server.Infrastructure.Localization;
using Credible.Server.Resources;
using Credible.Shared;
using Credible.Shared.Models.Settings;
using Microsoft.Extensions.Options;
using AuthenticationOptions = Credible.Server.Authentication.AuthenticationOptions;

namespace Credible.Server.Features.Settings;

/// <summary>
/// A setting that administrators can change at runtime.
/// </summary>
/// <param name="Group">The options class it belongs to.</param>
/// <param name="Path">The path within the group's section, e.g. <c>Smtp:EnableSsl</c>.</param>
/// <param name="GetName">Gets the display name, in the language of the request.</param>
/// <param name="GetDescription">Gets what it does, in the language of the request.</param>
/// <param name="Type">The kind of value.</param>
public sealed record RuntimeSettingDefinition(
    RuntimeSettingGroup Group,
    string Path,
    Func<string> GetName,
    Func<string> GetDescription,
    RuntimeSettingType Type
)
{
    /// <summary>
    /// The values a <see cref="RuntimeSettingType.Choice"/> or <see cref="RuntimeSettingType.Language"/> can have.
    /// </summary>
    public IReadOnlyList<string> Choices { get; init; } = [];

    /// <summary>
    /// When it applies, e.g. only for one email provider; null if it always does.
    /// </summary>
    public RuntimeSettingCondition? AppliesWhen { get; init; }

    /// <summary>
    /// Whether the value is secret: stored encrypted, left out of the audit log and never returned.
    /// </summary>
    public bool IsSensitive { get; init; }

    /// <summary>
    /// The display name.
    /// </summary>
    public string Name => GetName();

    /// <summary>
    /// What it does.
    /// </summary>
    public string Description => GetDescription();

    /// <summary>
    /// The configuration key, e.g. <c>Credible:Email:Smtp:EnableSsl</c>.
    /// </summary>
    public string Key => ConfigurationPath.Combine(Group.Section, Path);

    /// <summary>
    /// Whether a change takes effect only after a restart, because the value is read once on startup.
    /// </summary>
    public bool RequiresRestart { get; init; }

    /// <summary>
    /// The built-in default, the value of a new options instance, formatted as in the configuration.
    /// </summary>
    public string? GetDefault() => Format(Group.GetDefault(Path));

    /// <summary>
    /// Whether <paramref name="value"/> is a valid value of the type, and the value as it's stored (e.g. <c>true</c>
    /// for <c>True</c>).
    /// </summary>
    /// <param name="value">The value, as entered.</param>
    /// <param name="normalized">The value as it's stored.</param>
    /// <param name="error">Why it's invalid.</param>
    public bool TryNormalize(string value, out string normalized, out string? error)
    {
        normalized = value;
        error = null;
        switch (Type)
        {
            case RuntimeSettingType.Boolean when bool.TryParse(value.Trim(), out var boolean):
                normalized = boolean ? "true" : "false";
                return true;
            case RuntimeSettingType.Boolean:
                error = string.Format(CultureInfo.CurrentCulture, SettingsTexts.BooleanInvalid, Name);
                return false;

            case RuntimeSettingType.Integer
                when int.TryParse(
                    value.Trim(),
                    NumberStyles.AllowLeadingSign,
                    CultureInfo.InvariantCulture,
                    out var number
                ):
                normalized = number.ToString(CultureInfo.InvariantCulture);
                return true;
            case RuntimeSettingType.Integer:
                var isNumber = BigInteger.TryParse(
                    value.Trim(),
                    NumberStyles.AllowLeadingSign,
                    CultureInfo.InvariantCulture,
                    out _
                );
                error = string.Format(
                    CultureInfo.CurrentCulture,
                    isNumber ? SettingsTexts.IntegerOutOfRange : SettingsTexts.IntegerInvalid,
                    Name
                );
                return false;

            case RuntimeSettingType.ByteSize
                when long.TryParse(value.Trim(), NumberStyles.None, CultureInfo.InvariantCulture, out var size):
                normalized = size.ToString(CultureInfo.InvariantCulture);
                return true;
            case RuntimeSettingType.ByteSize:
                error = string.Format(CultureInfo.CurrentCulture, SettingsTexts.ByteSizeInvalid, Name);
                return false;

            case RuntimeSettingType.Duration
                when TimeSpan.TryParse(value.Trim(), CultureInfo.InvariantCulture, out var duration):
                normalized = duration.ToString("c", CultureInfo.InvariantCulture);
                return true;
            case RuntimeSettingType.Duration:
                error = string.Format(CultureInfo.CurrentCulture, SettingsTexts.DurationInvalid, Name);
                return false;

            case RuntimeSettingType.Choice
            or RuntimeSettingType.Language:
                var choice = Choices.FirstOrDefault(c => c.Equals(value.Trim(), StringComparison.OrdinalIgnoreCase));
                if (choice == null)
                {
                    error = string.Format(
                        CultureInfo.CurrentCulture,
                        SettingsTexts.ChoiceInvalid,
                        Name,
                        string.Join(", ", Choices)
                    );
                    return false;
                }

                normalized = choice;
                return true;

            default:
                if (value.Length > DataAccess.Entities.SettingEntity.MaxValueLength)
                {
                    error = string.Format(
                        CultureInfo.CurrentCulture,
                        SettingsTexts.TextTooLong,
                        Name,
                        DataAccess.Entities.SettingEntity.MaxValueLength
                    );
                    return false;
                }

                return true;
        }
    }

    private static string? Format(object? value) =>
        value switch
        {
            null => null,
            bool boolean => boolean ? "true" : "false",
            TimeSpan duration => duration.ToString("c", CultureInfo.InvariantCulture),
            IFormattable formattable => formattable.ToString(null, CultureInfo.InvariantCulture),
            _ => value.ToString(),
        };
}

/// <summary>
/// The runtime settings of one options class, which are validated together with its validators.
/// </summary>
public abstract class RuntimeSettingGroup
{
    private readonly Func<string> _getName;

    protected RuntimeSettingGroup(Func<string> getName, string section)
    {
        _getName = getName;
        Section = section;
    }

    /// <summary>
    /// The display name, e.g. <c>Email</c>.
    /// </summary>
    public string Name => _getName();

    /// <summary>
    /// The configuration section of the options class, e.g. <c>Credible:Email</c>.
    /// </summary>
    public string Section { get; }

    /// <summary>
    /// The value of a property of a new options instance.
    /// </summary>
    /// <param name="path">The property's path within the section, e.g. <c>Smtp:EnableSsl</c>.</param>
    public abstract object? GetDefault(string path);

    /// <summary>
    /// Binds the options from <paramref name="configuration"/>, applies the registered
    /// <see cref="IPostConfigureOptions{TOptions}"/> and validates them with the registered
    /// <see cref="IValidateOptions{TOptions}"/> (data annotations included).
    /// </summary>
    /// <param name="configuration">The configuration with the new values.</param>
    /// <param name="services">The services with the validators.</param>
    /// <returns>The validation failures.</returns>
    public abstract IReadOnlyList<string> Validate(IConfiguration configuration, IServiceProvider services);
}

/// <inheritdoc />
/// <typeparam name="TOptions">The options class.</typeparam>
public sealed class RuntimeSettingGroup<TOptions> : RuntimeSettingGroup
    where TOptions : class, new()
{
    public RuntimeSettingGroup(Func<string> getName, string section)
        : base(getName, section) { }

    public override object? GetDefault(string path)
    {
        object? value = new TOptions();
        foreach (var name in path.Split(ConfigurationPath.KeyDelimiter))
        {
            var property = value?.GetType().GetProperty(name, BindingFlags.Public | BindingFlags.Instance)
                ?? throw new InvalidOperationException($"{typeof(TOptions).Name} has no property {path}.");
            value = property.GetValue(value);
        }

        return value;
    }

    public override IReadOnlyList<string> Validate(IConfiguration configuration, IServiceProvider services)
    {
        var options = new TOptions();
        try
        {
            configuration.GetSection(Section).Bind(options);
        }
        catch (InvalidOperationException ex)
        {
            return [ex.Message];
        }

        // e.g. the defaults derived from other options, as the options monitor does before validating
        foreach (var postConfigure in services.GetServices<IPostConfigureOptions<TOptions>>())
        {
            postConfigure.PostConfigure(Options.DefaultName, options);
        }

        // the data annotations are checked first, for the messages alone: the framework's validator, which passes then,
        // wraps them in an English sentence for developers
        var failures = new List<ValidationResult>();
        if (
            !Validator.TryValidateObject(options, new ValidationContext(options), failures, validateAllProperties: true)
        )
        {
            return failures.Select(f => f.ErrorMessage!).ToList();
        }

        return services
            .GetServices<IValidateOptions<TOptions>>()
            .Select(v => v.Validate(Options.DefaultName, options))
            .Where(r => r.Failed)
            .SelectMany(r => r.Failures ?? [])
            .ToList();
    }
}

/// <summary>
/// The settings that administrators can change at runtime. Only these are stored in the database and read from it.
/// </summary>
public static class RuntimeSettingCatalog
{
    private static readonly RuntimeSettingGroup Authentication = new RuntimeSettingGroup<AuthenticationOptions>(
        () => SettingsTexts.GroupAuthentication,
        AuthenticationOptions.Section
    );

    private static readonly RuntimeSettingGroup Email = new RuntimeSettingGroup<EmailOptions>(
        () => SettingsTexts.GroupEmail,
        EmailOptions.Section
    );

    private static readonly RuntimeSettingGroup Localization = new RuntimeSettingGroup<LanguageOptions>(
        () => SettingsTexts.GroupLocalization,
        LanguageOptions.Section
    );

    private static readonly RuntimeSettingGroup Secrets = new RuntimeSettingGroup<SecretsOptions>(
        () => SettingsTexts.GroupSecrets,
        SecretsOptions.Section
    );

    /// <summary>
    /// The settings, in the order they're shown.
    /// </summary>
    public static IReadOnlyList<RuntimeSettingDefinition> All { get; } =
    [
        new(
            Authentication,
            nameof(AuthenticationOptions.AllowRegistration),
            () => SettingsTexts.AllowRegistration,
            () => SettingsTexts.AllowRegistrationDescription,
            RuntimeSettingType.Boolean
        ),
        new(
            Authentication,
            "AzureAd:AllowRegistration",
            () => SettingsTexts.AzureAdAllowRegistration,
            () => SettingsTexts.AzureAdAllowRegistrationDescription,
            RuntimeSettingType.Boolean
        ),
        new(
            Email,
            nameof(EmailOptions.Provider),
            () => SettingsTexts.Provider,
            () => SettingsTexts.ProviderDescription,
            RuntimeSettingType.Choice
        )
        {
            Choices = Enum.GetNames<EmailProviderType>(),
        },
        new(
            Email,
            nameof(EmailOptions.FromAddress),
            () => SettingsTexts.FromAddress,
            () => SettingsTexts.FromAddressDescription,
            RuntimeSettingType.Text
        ),
        new(
            Email,
            nameof(EmailOptions.FromName),
            () => SettingsTexts.FromName,
            () => SettingsTexts.FromNameDescription,
            RuntimeSettingType.Text
        ),
        new(
            Email,
            nameof(EmailOptions.Timeout),
            () => SettingsTexts.Timeout,
            () => SettingsTexts.TimeoutDescription,
            RuntimeSettingType.Duration
        ),
        new(
            Email,
            "Smtp:EnableSsl",
            () => SettingsTexts.SmtpEnableSsl,
            () => SettingsTexts.SmtpEnableSslDescription,
            RuntimeSettingType.Boolean
        )
        {
            AppliesWhen = new RuntimeSettingCondition(
                ConfigurationPath.Combine(EmailOptions.Section, nameof(EmailOptions.Provider)),
                nameof(EmailProviderType.Smtp)
            ),
        },
        new(
            Email,
            "SendGrid:ApiKey",
            () => SettingsTexts.SendGridApiKey,
            () => SettingsTexts.SendGridApiKeyDescription,
            RuntimeSettingType.Text
        )
        {
            AppliesWhen = new RuntimeSettingCondition(
                ConfigurationPath.Combine(EmailOptions.Section, nameof(EmailOptions.Provider)),
                nameof(EmailProviderType.SendGrid)
            ),
            IsSensitive = true,
        },
        new(
            Secrets,
            nameof(SecretsOptions.MaxFileSize),
            () => SettingsTexts.MaxFileSize,
            () => SettingsTexts.MaxFileSizeDescription,
            RuntimeSettingType.ByteSize
        ),
        new(
            Secrets,
            nameof(SecretsOptions.MaxVersions),
            () => SettingsTexts.MaxVersions,
            () => SettingsTexts.MaxVersionsDescription,
            RuntimeSettingType.Integer
        ),
        new(
            Secrets,
            nameof(SecretsOptions.BlockExpired),
            () => SettingsTexts.BlockExpired,
            () => SettingsTexts.BlockExpiredDescription,
            RuntimeSettingType.Boolean
        ),
        new(
            Secrets,
            nameof(SecretsOptions.ExpiryWarningDays),
            () => SettingsTexts.ExpiryWarningDays,
            () => SettingsTexts.ExpiryWarningDaysDescription,
            RuntimeSettingType.Integer
        ),
        new(
            Localization,
            nameof(LanguageOptions.DefaultLanguage),
            () => SettingsTexts.DefaultLanguage,
            () => SettingsTexts.DefaultLanguageDescription,
            RuntimeSettingType.Language
        )
        {
            Choices = Languages.Supported,
        },
    ];

    /// <summary>
    /// The setting with the key, ignoring case, or null if it can't be changed at runtime.
    /// </summary>
    /// <param name="key">The configuration key.</param>
    public static RuntimeSettingDefinition? Find(string key) =>
        All.FirstOrDefault(d => d.Key.Equals(key, StringComparison.OrdinalIgnoreCase));
}
