using System.Text.Json;
using Credible.CLI.Commands;
using Microsoft.Extensions.Configuration;

namespace Credible.CLI.Manifest;

/// <summary>
/// Finds and reads the project's <c>credible.json</c>: the file of <c>--manifest</c> or <c>CREDIBLE_MANIFEST</c>, or
/// the first <c>credible.json</c> in the current directory and its parents. It's read once, when the first command
/// needs the configuration, and its server and environment become configuration
/// (<see cref="ManifestConfigurationSource"/>).
/// </summary>
public interface IManifestProvider
{
    /// <summary>
    /// The manifest of <c>--manifest</c>; set while the command line is parsed, before the manifest is read.
    /// </summary>
    string? ExplicitPath { get; set; }

    /// <summary>
    /// The manifest, or null if there is none. A manifest that can't be read fails with
    /// <see cref="Globals.ExitCodes.InvalidArgument"/>.
    /// </summary>
    LoadedManifest? Get();
}

public sealed class ManifestProvider : IManifestProvider
{
    /// <summary>
    /// The environment variable with the manifest's path.
    /// </summary>
    public const string Variable = "CREDIBLE_MANIFEST";

    private readonly ManifestConfigurationSource _configuration;
    private readonly ICliEnvironment _environment;
    private readonly ILogger<ManifestProvider> _logger;
    private readonly Lock _lock = new();
    private bool _loaded;
    private LoadedManifest? _manifest;

    public ManifestProvider(
        IConfigurationManager configuration,
        ICliEnvironment environment,
        ILogger<ManifestProvider> logger
    )
    {
        _configuration = ManifestConfigurationSource.Insert(configuration);
        _environment = environment;
        _logger = logger;
    }

    public string? ExplicitPath { get; set; }

    public LoadedManifest? Get()
    {
        lock (_lock)
        {
            if (!_loaded)
            {
                _manifest = Load();
                _loaded = true;
                if (_manifest != null)
                {
                    _configuration.Provider.Set(_manifest.Content);
                }
            }

            return _manifest;
        }
    }

    private LoadedManifest? Load()
    {
        var path = ExplicitPath ?? _environment.GetEnvironmentVariable(Variable);
        if (!string.IsNullOrEmpty(path))
        {
            path = Path.GetFullPath(path, _environment.CurrentDirectory);
            if (Directory.Exists(path))
            {
                path = Path.Combine(path, ProjectManifest.FileName);
            }

            if (!File.Exists(path))
            {
                throw Invalid($"The manifest {path} does not exist.");
            }
        }
        else
        {
            path = Find(_environment.CurrentDirectory);
            if (path == null)
            {
                return null;
            }
        }

        _logger.LogDebug("Reading the manifest {path}.", path);

        ProjectManifest? manifest;
        try
        {
            using var stream = File.OpenRead(path);
            manifest = JsonSerializer.Deserialize(stream, ManifestJsonContext.Default.ProjectManifest);
        }
        catch (JsonException ex)
        {
            throw Invalid($"The manifest {path} is invalid: {ex.Message}");
        }

        if (manifest == null)
        {
            throw Invalid($"The manifest {path} is empty.");
        }

        var errors = Validate(manifest).ToList();
        if (errors.Count > 0)
        {
            throw Invalid(
                $"The manifest {path} is invalid:{Environment.NewLine}  {string.Join(Environment.NewLine + "  ", errors)}"
            );
        }

        return new LoadedManifest(path, manifest);
    }

    /// <summary>
    /// The first <c>credible.json</c> in the directory or its parents, or null.
    /// </summary>
    public static string? Find(string directory)
    {
        for (var current = new DirectoryInfo(directory); current != null; current = current.Parent)
        {
            var path = Path.Combine(current.FullName, ProjectManifest.FileName);
            if (File.Exists(path))
            {
                return path;
            }
        }

        return null;
    }

    /// <summary>
    /// The problems of a manifest, e.g. an entry without a secret.
    /// </summary>
    public static IEnumerable<string> Validate(ProjectManifest manifest)
    {
        if (manifest.Server is { Length: > 0 } server && !Uri.TryCreate(server, UriKind.Absolute, out _))
        {
            yield return $"server: '{server}' is not a URL.";
        }

        if (
            manifest.Environment is { Length: > 0 } environment
            && !Shared.Models.Environments.EnvironmentNames.IsValid(environment)
        )
        {
            yield return $"environment: '{environment}' is not a valid environment name.";
        }

        foreach (var (name, secret) in manifest.Env)
        {
            if (!SecretVariables.IsValidName(name))
            {
                yield return $"env: '{name}' is not a valid variable name.";
            }

            if (string.IsNullOrWhiteSpace(secret))
            {
                yield return $"env: {name} has no secret.";
            }
        }

        for (var i = 0; i < manifest.Files.Count; i++)
        {
            var file = manifest.Files[i];
            if (string.IsNullOrWhiteSpace(file.Secret) || string.IsNullOrWhiteSpace(file.Path))
            {
                yield return $"files[{i}]: needs a secret and a path.";
            }
        }

        for (var i = 0; i < manifest.Transforms.Count; i++)
        {
            var transform = manifest.Transforms[i];
            if (string.IsNullOrWhiteSpace(transform.Transform) || string.IsNullOrWhiteSpace(transform.File))
            {
                yield return $"transforms[{i}]: needs a transform and a file.";
            }
        }
    }

    private static CliException Invalid(string message) =>
        new(Globals.ExitCodes.InvalidArgument, logMessage: true, message: message);
}
