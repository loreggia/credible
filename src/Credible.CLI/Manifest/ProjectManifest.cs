using System.Text.Json.Serialization;

namespace Credible.CLI.Manifest;

/// <summary>
/// A project's <c>credible.json</c>: which secrets the project needs, as environment variables, files and transformed
/// files. It is meant to be committed and holds no secrets, only their paths. Paths of files are relative to the
/// manifest's directory, paths of secrets and transforms to its <see cref="Scope"/>.
/// </summary>
/// <example>
/// <code>
/// {
///   "server": "https://credible.example.com",
///   "environment": "dev",
///   "scope": "MyApp",
///   "env": { "ConnectionStrings__Db": "Db", "API_KEY": "ApiKey", "SHARED": "/Shared/Key" },
///   "files": [{ "secret": "cert.pfx", "path": "certs/app.pfx" }],
///   "transforms": [{ "transform": "appsettings", "file": "appsettings.Local.json", "source": "appsettings.json" }]
/// }
/// </code>
/// </example>
public sealed class ProjectManifest
{
    /// <summary>
    /// The file name the CLI looks for, in the current directory and its parents.
    /// </summary>
    public const string FileName = "credible.json";

    /// <summary>
    /// The JSON schema, for editors; ignored.
    /// </summary>
    [JsonPropertyName("$schema")]
    public string? Schema { get; set; }

    /// <summary>
    /// The server's URL; options and environment variables win over it.
    /// </summary>
    public string? Server { get; set; }

    /// <summary>
    /// The environment whose values are read; options and environment variables win over it.
    /// </summary>
    public string? Environment { get; set; }

    /// <summary>
    /// The folder that the secret and transform paths of the manifest and of the command line are relative to, e.g.
    /// <c>MyApp/Backend</c>; a path that starts with <c>/</c> is absolute. Options and environment variables win over
    /// it.
    /// </summary>
    public string? Scope { get; set; }

    /// <summary>
    /// The environment variables of <c>run</c> and the entries of <c>export</c>: the variable's name and the secret's
    /// path.
    /// </summary>
    public Dictionary<string, string> Env { get; set; } = [];

    /// <summary>
    /// The files of file secrets that <c>pull</c> writes.
    /// </summary>
    public List<ManifestFile> Files { get; set; } = [];

    /// <summary>
    /// The transforms that <c>pull</c> runs.
    /// </summary>
    public List<ManifestTransform> Transforms { get; set; } = [];
}

/// <summary>
/// A file secret that <c>pull</c> writes.
/// </summary>
public sealed class ManifestFile
{
    /// <summary>
    /// The secret's path.
    /// </summary>
    public string Secret { get; set; } = "";

    /// <summary>
    /// Where the file is written, relative to the manifest's directory.
    /// </summary>
    public string Path { get; set; } = "";
}

/// <summary>
/// A transform that <c>pull</c> runs.
/// </summary>
public sealed class ManifestTransform
{
    /// <summary>
    /// The transform's path, e.g. <c>MyApp/appsettings</c>.
    /// </summary>
    public string Transform { get; set; } = "";

    /// <summary>
    /// The file that is written, relative to the manifest's directory.
    /// </summary>
    public string File { get; set; } = "";

    /// <summary>
    /// The file that is transformed, relative to the manifest's directory; null to transform <see cref="File"/> in
    /// place.
    /// </summary>
    public string? Source { get; set; }
}

[JsonSourceGenerationOptions(
    PropertyNamingPolicy = JsonKnownNamingPolicy.CamelCase,
    ReadCommentHandling = System.Text.Json.JsonCommentHandling.Skip,
    AllowTrailingCommas = true,
    UnmappedMemberHandling = JsonUnmappedMemberHandling.Disallow,
    RespectRequiredConstructorParameters = true
)]
[JsonSerializable(typeof(ProjectManifest))]
internal sealed partial class ManifestJsonContext : JsonSerializerContext;
