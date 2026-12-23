using System.Globalization;
using System.Reflection;
using Credible.Server.Features.Secrets;
using Credible.Server.Infrastructure.Email;
using Credible.Shared.Models.Settings;
using Microsoft.Extensions.Options;
using AuthenticationOptions = Credible.Server.Authentication.AuthenticationOptions;

namespace Credible.Server.Features.Settings;

/// <summary>
/// A setting that administrators can change at runtime.
/// </summary>
/// <param name="Group">The options class it belongs to.</param>
/// <param name="Path">The path within the group's section, e.g. <c>Smtp:EnableSsl</c>.</param>
/// <param name="Name">The display name.</param>
/// <param name="Description">What it does.</param>
/// <param name="Type">The kind of value.</param>
public sealed record RuntimeSettingDefinition(
    RuntimeSettingGroup Group,
    string Path,
    string Name,
    string Description,
    RuntimeSettingType Type
)
{
    /// <summary>
    /// The values a <see cref="RuntimeSettingType.Choice"/> can have.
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
                error = $"{Name} must be true or false.";
                return false;

            case RuntimeSettingType.Integer
                when long.TryParse(
                    value.Trim(),
                    NumberStyles.AllowLeadingSign,
                    CultureInfo.InvariantCulture,
                    out var number
                ):
                normalized = number.ToString(CultureInfo.InvariantCulture);
                return true;
            case RuntimeSettingType.Integer:
                error = $"{Name} must be a whole number.";
                return false;

            case RuntimeSettingType.ByteSize
                when long.TryParse(value.Trim(), NumberStyles.None, CultureInfo.InvariantCulture, out var size):
                normalized = size.ToString(CultureInfo.InvariantCulture);
                return true;
            case RuntimeSettingType.ByteSize:
                error = $"{Name} must be a number of bytes.";
                return false;

            case RuntimeSettingType.Duration
                when TimeSpan.TryParse(value.Trim(), CultureInfo.InvariantCulture, out var duration):
                normalized = duration.ToString("c", CultureInfo.InvariantCulture);
                return true;
            case RuntimeSettingType.Duration:
                error = $"{Name} must be a duration such as 00:00:10.";
                return false;

            case RuntimeSettingType.Choice:
                var choice = Choices.FirstOrDefault(c => c.Equals(value.Trim(), StringComparison.OrdinalIgnoreCase));
                if (choice == null)
                {
                    error = $"{Name} must be one of {string.Join(", ", Choices)}.";
                    return false;
                }

                normalized = choice;
                return true;

            default:
                if (value.Length > DataAccess.Entities.SettingEntity.MaxValueLength)
                {
                    error = $"{Name} can have at most {DataAccess.Entities.SettingEntity.MaxValueLength} characters.";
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
    protected RuntimeSettingGroup(string name, string section)
    {
        Name = name;
        Section = section;
    }

    /// <summary>
    /// The display name, e.g. <c>Email</c>.
    /// </summary>
    public string Name { get; }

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
    public RuntimeSettingGroup(string name, string section)
        : base(name, section) { }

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
        "Authentication",
        AuthenticationOptions.Section
    );

    private static readonly RuntimeSettingGroup Email = new RuntimeSettingGroup<EmailOptions>(
        "Email",
        EmailOptions.Section
    );

    private static readonly RuntimeSettingGroup Secrets = new RuntimeSettingGroup<SecretsOptions>(
        "Secrets",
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
            "Allow registration",
            "Whether visitors can create a local account on the registration page. When off, administrators create the users.",
            RuntimeSettingType.Boolean
        ),
        new(
            Authentication,
            "AzureAd:AllowRegistration",
            "Allow Azure AD registration",
            "Whether an Azure AD login without a matching account creates one. When off, only users that already exist (matched by email) can sign in with Azure AD.",
            RuntimeSettingType.Boolean
        ),
        new(
            Email,
            nameof(EmailOptions.Provider),
            "Provider",
            "How mails are sent: through an SMTP server (the connection string ConnectionStrings:Smtp) or through SendGrid.",
            RuntimeSettingType.Choice
        )
        {
            Choices = Enum.GetNames<EmailProviderType>(),
        },
        new(
            Email,
            nameof(EmailOptions.FromAddress),
            "From address",
            "The address mails are sent from. Without one, credible@ and the host of the authority.",
            RuntimeSettingType.Text
        ),
        new(
            Email,
            nameof(EmailOptions.FromName),
            "From name",
            "The name mails are sent from.",
            RuntimeSettingType.Text
        ),
        new(
            Email,
            nameof(EmailOptions.Timeout),
            "Timeout",
            "How long sending a mail may take before it's cancelled. Mails are sent while the user waits, so this should be short.",
            RuntimeSettingType.Duration
        ),
        new(
            Email,
            "Smtp:EnableSsl",
            "SMTP: use SSL",
            "Whether the connection to the SMTP server is encrypted.",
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
            "SendGrid: API key",
            "The API key for sending mails through SendGrid.",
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
            "Maximum file size",
            "The largest file a file secret can hold, per environment.",
            RuntimeSettingType.ByteSize
        ),
        new(
            Secrets,
            nameof(SecretsOptions.MaxVersions),
            "Versions to keep",
            "How many versions are kept of a secret's default value and of each override, the current one included; 0 keeps all.",
            RuntimeSettingType.Integer
        ),
        new(
            Secrets,
            nameof(SecretsOptions.BlockExpired),
            "Block expired values",
            "Whether expired values are refused like revoked ones. When off, they're still served, with a warning.",
            RuntimeSettingType.Boolean
        ),
        new(
            Secrets,
            nameof(SecretsOptions.ExpiryWarningDays),
            "Expiry warning (days)",
            "How many days before a value expires it's shown as expiring and a mail is sent.",
            RuntimeSettingType.Integer
        ),
    ];

    /// <summary>
    /// The setting with the key, ignoring case, or null if it can't be changed at runtime.
    /// </summary>
    /// <param name="key">The configuration key.</param>
    public static RuntimeSettingDefinition? Find(string key) =>
        All.FirstOrDefault(d => d.Key.Equals(key, StringComparison.OrdinalIgnoreCase));
}
