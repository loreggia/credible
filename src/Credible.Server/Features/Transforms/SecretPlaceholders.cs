using System.Text.RegularExpressions;
using Credible.Server.Features.Secrets;
using Credible.Server.Infrastructure;
using Credible.Shared.Models.Secrets;

namespace Credible.Server.Features.Transforms;

/// <summary>
/// Resolves secret placeholders (<c>${secret:Folder/Sub/Name}</c>) with the values of the secrets, read with the
/// caller's folder permissions, in one environment.
/// </summary>
public sealed partial class SecretPlaceholders
{
    private readonly string? _environment;
    private readonly GetSecretValue.Handler _getSecretValue;
    private readonly Dictionary<string, string> _values = new(StringComparer.OrdinalIgnoreCase);

    /// <param name="getSecretValue">Reads the secrets.</param>
    /// <param name="environment">The environment whose values are used, by name; null for the default values.</param>
    public SecretPlaceholders(GetSecretValue.Handler getSecretValue, string? environment = null)
    {
        _getSecretValue = getSecretValue;
        _environment = environment;
    }

    /// <summary>
    /// Replaces every placeholder in <paramref name="text"/>. Each secret is read once per instance.
    /// </summary>
    /// <exception cref="SecretPlaceholderException">A secret doesn't exist or can't be read.</exception>
    public async Task<string> ReplaceAsync(string text, CancellationToken cancellationToken = default)
    {
        var paths = PlaceholderRegex().Matches(text).Select(m => GetPath(m)).Distinct(StringComparer.OrdinalIgnoreCase);

        foreach (var path in paths.Where(p => !_values.ContainsKey(p)))
        {
            try
            {
                var secret = await _getSecretValue.HandleAsync(
                    new GetSecretValueRequest(path, _environment),
                    cancellationToken
                );
                if (secret.Kind == SecretKind.File)
                {
                    throw ApiException.BadRequest("It's a file secret, which can't be inserted into text.");
                }

                _values[path] = secret.Value ?? string.Empty;
            }
            catch (ApiException ex)
            {
                throw new SecretPlaceholderException($"The secret '{path}' can't be read: {ex.Message}", ex);
            }
        }

        return PlaceholderRegex().Replace(text, m => _values[GetPath(m)]);
    }

    private static string GetPath(Match match) => match.Groups["path"].Value.Trim().Trim('/');

    [GeneratedRegex(@"\$\{secret:(?<path>[^}]+)\}", RegexOptions.None, matchTimeoutMilliseconds: 1000)]
    private static partial Regex PlaceholderRegex();
}

public sealed class SecretPlaceholderException(string message, Exception innerException)
    : Exception(message, innerException);
