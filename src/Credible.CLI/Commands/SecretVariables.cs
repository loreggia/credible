using Credible.CLI.Api;
using Credible.CLI.Commands.Secret;
using Credible.CLI.Configuration;
using Credible.CLI.Manifest;
using Credible.Shared.Models.Secrets;

namespace Credible.CLI.Commands;

/// <summary>
/// A variable of <c>run</c> or <c>export</c>: its name, the secret's path and its value.
/// </summary>
public sealed record SecretVariable(string Name, string Path, string Value);

/// <summary>
/// The variables of <c>run</c> and <c>export</c>: the <c>env</c> of the project's <c>credible.json</c> and the
/// <c>--env NAME=path</c> options, whose values are read in one request.
/// </summary>
public static class SecretVariables
{
    public static readonly Option<string[]> EnvOption = new("--env")
    {
        Description =
            $"A variable as NAME=Folder/Secret, in addition to the env of {ProjectManifest.FileName} (and winning over it); can be repeated",
        Arity = ArgumentArity.OneOrMore,
        AllowMultipleArgumentsPerToken = false,
    };

    static SecretVariables()
    {
        EnvOption.Validators.Add(result =>
        {
            foreach (var value in result.GetValue(EnvOption) ?? [])
            {
                if (!TryParse(value, out _, out _))
                {
                    result.AddError($"'{value}' is not NAME=Folder/Secret.");
                }
            }
        });
    }

    /// <summary>
    /// Whether the name can be an environment variable's name: not empty, without '=' and NUL. Formats for shells and
    /// pipelines need more, see <see cref="SecretOutput.IsValidVariableName"/>.
    /// </summary>
    public static bool IsValidName(string name) => name.Length > 0 && name.IndexOfAny(['=', '\0']) < 0;

    private static bool TryParse(string value, out string name, out string path)
    {
        var index = value.IndexOf('=', StringComparison.Ordinal);
        name = index > 0 ? value[..index].Trim() : "";
        path = index > 0 ? value[(index + 1)..].Trim() : "";
        return IsValidName(name) && path.Length > 0;
    }

    /// <summary>
    /// The variables to read, by name: the manifest's, then the options', which win. Their paths are resolved in the
    /// scope.
    /// </summary>
    public static IReadOnlyList<(string Name, string Path)> Collect(
        LoadedManifest? manifest,
        ParseResult parseResult,
        ScopeOptions scope
    )
    {
        var variables = new Dictionary<string, string>(StringComparer.Ordinal);
        foreach (var (name, path) in manifest?.Content.Env ?? [])
        {
            variables[name] = scope.Resolve(path);
        }

        foreach (var value in parseResult.GetValue(EnvOption) ?? [])
        {
            TryParse(value, out var name, out var path);
            variables[name] = scope.Resolve(path);
        }

        return variables.Select(v => (v.Key, v.Value)).ToList();
    }

    /// <summary>
    /// Reads the values of the variables, in requests of at most <see cref="GetSecretValuesRequest.MaxSecrets"/>
    /// secrets. Every secret that can't be read is logged; then it fails with the exit code of the first one.
    /// </summary>
    public static async Task<IReadOnlyList<SecretVariable>> ReadAsync(
        IApiClient apiClient,
        IReadOnlyList<(string Name, string Path)> variables,
        string? environment,
        ILogger logger,
        ParseResult parseResult,
        CancellationToken cancellationToken
    )
    {
        // each secret once, even if several variables use it
        var paths = variables.Select(v => v.Path).Distinct(StringComparer.OrdinalIgnoreCase).ToList();
        var items = new Dictionary<string, SecretValueItem>(StringComparer.OrdinalIgnoreCase);
        foreach (var chunk in paths.Chunk(GetSecretValuesRequest.MaxSecrets))
        {
            var response = await apiClient.GetSecretValuesAsync(
                new GetSecretValuesRequest(chunk.Select(p => new SecretValueReference(p)).ToList(), environment),
                cancellationToken
            );
            foreach (var item in response.Items)
            {
                items[item.Path] = item;
            }
        }

        int? exitCode = null;
        var result = new List<SecretVariable>(variables.Count);
        foreach (var (name, path) in variables)
        {
            var item = items.GetValueOrDefault(path);
            int? error = item switch
            {
                null => Fail(logger, $"{path} ({name}): the server didn't return it.", Globals.ExitCodes.RequestFailed),
                { Error: { } code } => Fail(logger, $"{item.Message ?? code.ToString()} ({name})", ExitCode(code)),
                { Kind: SecretKind.File } => Fail(
                    logger,
                    $"{path} ({name}) is a file secret; add it to the files of {ProjectManifest.FileName} and use 'pull'.",
                    Globals.ExitCodes.InvalidArgument
                ),
                _ when !SecretExpiryCheck.Check(logger, path, item.Expiry, parseResult) => Globals
                    .ExitCodes
                    .SecretExpired,
                _ => null,
            };

            if (error != null)
            {
                exitCode ??= error;
                continue;
            }

            result.Add(new SecretVariable(name, path, item!.Value ?? ""));
        }

        if (exitCode is { } failure)
        {
            throw new CliException(failure);
        }

        return result;
    }

    private static int Fail(ILogger logger, string message, int exitCode)
    {
        logger.LogError("{error}", message);
        return exitCode;
    }

    private static int ExitCode(SecretValueError error) =>
        error switch
        {
            SecretValueError.NotFound => Globals.ExitCodes.SecretNotFound,
            SecretValueError.Forbidden => Globals.ExitCodes.PermissionDenied,
            SecretValueError.Gone => Globals.ExitCodes.SecretRevoked,
            _ => Globals.ExitCodes.InvalidArgument,
        };
}
