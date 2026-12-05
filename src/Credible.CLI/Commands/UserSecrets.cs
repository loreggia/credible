using System.Text.Encodings.Web;
using System.Text.Json;
using System.Text.Json.Nodes;
using System.Xml;
using System.Xml.Linq;

namespace Credible.CLI.Commands;

/// <summary>
/// The secrets.json of .NET's user secrets (<c>dotnet user-secrets</c>), for <c>export --format dotnet-user-secrets</c>.
/// </summary>
public static class UserSecrets
{
    /// <summary>
    /// The path of the project's secrets.json: <c>%APPDATA%\Microsoft\UserSecrets\&lt;id&gt;\secrets.json</c> on
    /// Windows, <c>~/.microsoft/usersecrets/&lt;id&gt;/secrets.json</c> elsewhere.
    /// </summary>
    /// <param name="userSecretsId">The id, or null for the UserSecretsId of the project file in the current
    /// directory.</param>
    /// <param name="environment">The process environment.</param>
    /// <param name="logger">The logger.</param>
    public static string GetPath(string? userSecretsId, ICliEnvironment environment, ILogger logger)
    {
        var id = userSecretsId ?? ReadId(environment.CurrentDirectory, logger);
        if (id.Length == 0 || id.IndexOfAny([.. Path.GetInvalidFileNameChars(), '/', '\\']) >= 0 || id is "." or "..")
        {
            logger.LogError("'{id}' is not a valid UserSecretsId.", id);
            throw new CliException(Globals.ExitCodes.InvalidArgument);
        }

        if (OperatingSystem.IsWindows())
        {
            var appData = environment.GetEnvironmentVariable("APPDATA");
            if (string.IsNullOrEmpty(appData))
            {
                logger.LogError("APPDATA is not set, so the user secrets can't be found.");
                throw new CliException(Globals.ExitCodes.InvalidArgument);
            }

            return Path.Combine(appData, "Microsoft", "UserSecrets", id, "secrets.json");
        }

        var home = environment.GetEnvironmentVariable("HOME");
        if (string.IsNullOrEmpty(home))
        {
            logger.LogError("HOME is not set, so the user secrets can't be found.");
            throw new CliException(Globals.ExitCodes.InvalidArgument);
        }

        return Path.Combine(home, ".microsoft", "usersecrets", id, "secrets.json");
    }

    /// <summary>
    /// Sets the variables in the secrets.json, keeping its other entries; <c>__</c> in a name becomes <c>:</c>, the
    /// separator of .NET's configuration keys.
    /// </summary>
    public static async Task MergeAsync(string path, IEnumerable<SecretVariable> values, CancellationToken ct)
    {
        var secrets = new JsonObject();
        if (File.Exists(path))
        {
            var text = await File.ReadAllTextAsync(path, ct);
            if (!string.IsNullOrWhiteSpace(text))
            {
                try
                {
                    secrets =
                        JsonNode.Parse(
                            text,
                            documentOptions: new JsonDocumentOptions
                            {
                                CommentHandling = JsonCommentHandling.Skip,
                                AllowTrailingCommas = true,
                            }
                        ) as JsonObject
                        ?? throw new JsonException("It isn't a JSON object.");
                }
                catch (JsonException ex)
                {
                    throw new CliException(
                        Globals.ExitCodes.InvalidArgument,
                        logMessage: true,
                        message: $"The user secrets {path} can't be read: {ex.Message}"
                    );
                }
            }
        }

        foreach (var value in values)
        {
            secrets[value.Name.Replace("__", ":", StringComparison.Ordinal)] = value.Value;
        }

        using var buffer = new MemoryStream();
        using (
            var writer = new Utf8JsonWriter(
                buffer,
                new JsonWriterOptions { Indented = true, Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping }
            )
        )
        {
            secrets.WriteTo(writer);
        }

        await PrivateFile.WriteAsync(path, buffer.ToArray(), ct);
    }

    private static string ReadId(string directory, ILogger logger)
    {
        var projects = Directory
            .GetFiles(directory, "*.*proj")
            .Where(p => p.EndsWith("proj", StringComparison.OrdinalIgnoreCase))
            .ToList();
        if (projects.Count != 1)
        {
            logger.LogError(
                projects.Count == 0
                    ? "There is no project file in {directory}; pass --user-secrets-id."
                    : "There are several project files in {directory}; pass --user-secrets-id.",
                directory
            );
            throw new CliException(Globals.ExitCodes.InvalidArgument);
        }

        string? id;
        try
        {
            id = XDocument
                .Load(projects[0])
                .Descendants()
                .FirstOrDefault(e => e.Name.LocalName == "UserSecretsId")
                ?.Value.Trim();
        }
        catch (XmlException ex)
        {
            logger.LogError("The project file {path} can't be read: {error}", projects[0], ex.Message);
            throw new CliException(Globals.ExitCodes.InvalidArgument);
        }

        if (string.IsNullOrEmpty(id))
        {
            logger.LogError(
                "{path} has no UserSecretsId; run 'dotnet user-secrets init' or pass --user-secrets-id.",
                projects[0]
            );
            throw new CliException(Globals.ExitCodes.InvalidArgument);
        }

        return id;
    }
}
