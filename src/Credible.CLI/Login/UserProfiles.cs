using System.Text.Json;
using System.Text.Json.Serialization;

namespace Credible.CLI.Login;

/// <summary>
/// The user's <c>config.json</c>: the server and default environment of each profile. It holds no secrets; the logins
/// are in <c>credentials.json</c> (<see cref="CredentialStore"/>).
/// </summary>
/// <example>
/// <code>
/// { "profiles": { "default": { "server": "https://credible.example.com", "environment": "dev" } }, "updateCheck": false }
/// </code>
/// </example>
public sealed class UserConfig
{
    public const string FileName = "config.json";

    public Dictionary<string, UserProfile> Profiles { get; set; } = new(StringComparer.Ordinal);

    /// <summary>
    /// <c>false</c> turns off the hint about a newer release of the CLI (<see cref="Update.UpdateNotifier"/>).
    /// </summary>
    public bool? UpdateCheck { get; set; }
}

/// <summary>
/// A profile: the server the CLI uses when neither an option, an environment variable nor the project's
/// <c>credible.json</c> names one, and the default environment.
/// </summary>
public sealed class UserProfile
{
    public string? Server { get; set; }

    public string? Environment { get; set; }
}

[JsonSourceGenerationOptions(
    JsonSerializerDefaults.Web,
    WriteIndented = true,
    DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull,
    ReadCommentHandling = JsonCommentHandling.Skip,
    AllowTrailingCommas = true
)]
[JsonSerializable(typeof(UserConfig))]
[JsonSerializable(typeof(StoredCredentials))]
internal sealed partial class LoginJsonContext : JsonSerializerContext;
