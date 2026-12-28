using System.Globalization;
using System.Net;
using System.Text.RegularExpressions;
using Credible.Server.Features.Secrets;
using Credible.Server.Infrastructure;
using Credible.Server.Resources;
using Credible.Shared.Models.Secrets;

namespace Credible.Server.Features.Transforms;

/// <summary>
/// Resolves secret placeholders (<c>${secret:Folder/Sub/Name}</c>) with the values of the secrets, read with the
/// caller's folder permissions, in one environment. A placeholder without a folder (<c>${secret:Name}</c>) is a
/// secret in the transform's folder.
/// </summary>
public sealed partial class SecretPlaceholders
{
    private readonly string? _environment;
    private readonly string? _folderPath;
    private readonly bool _skipRevoked;
    private readonly bool _failOnExpired;
    private readonly GetSecretValue.Handler _getSecretValue;
    private readonly Dictionary<string, string> _skipped = new(StringComparer.OrdinalIgnoreCase);
    private readonly Dictionary<string, string> _values = new(StringComparer.OrdinalIgnoreCase);
    private readonly List<string> _expiryWarnings = [];

    /// <summary>
    /// A warning for each refused (revoked, or expired and blocked) value whose placeholders were left as they are,
    /// and for each value that has expired or expires soon.
    /// </summary>
    public IReadOnlyList<string> Warnings => [.. _skipped.Values, .. _expiryWarnings];

    /// <summary>
    /// Creates a resolver that reads every secret once.
    /// </summary>
    /// <param name="getSecretValue">Reads the secrets.</param>
    /// <param name="environment">The environment whose values are used, by name; null for the default values.</param>
    /// <param name="folderPath">The path of the transform's folder, for placeholders without a folder; null if the
    /// transform has no folder yet.</param>
    /// <param name="skipRevoked">Whether placeholders of revoked values (and of expired ones, if they're blocked) are
    /// left as they are, with a warning, instead of failing.</param>
    /// <param name="failOnExpired">Whether a placeholder of an expired value fails instead of adding a
    /// warning.</param>
    public SecretPlaceholders(
        GetSecretValue.Handler getSecretValue,
        string? environment = null,
        string? folderPath = null,
        bool skipRevoked = false,
        bool failOnExpired = false
    )
    {
        _getSecretValue = getSecretValue;
        _environment = environment;
        _skipRevoked = skipRevoked;
        _failOnExpired = failOnExpired;
        _folderPath = string.IsNullOrEmpty(folderPath) ? null : folderPath;
    }

    /// <summary>
    /// Replaces every placeholder in <paramref name="text"/>. Each secret is read once per instance.
    /// </summary>
    /// <param name="text">The text.</param>
    /// <param name="cancellationToken">The cancellation token.</param>
    /// <exception cref="SecretPlaceholderException">A secret doesn't exist or can't be read.</exception>
    public async Task<string> ReplaceAsync(string text, CancellationToken cancellationToken = default)
    {
        var paths = PlaceholderRegex().Matches(text).Select(GetPath).Distinct(StringComparer.OrdinalIgnoreCase);

        foreach (var path in paths.Where(p => !_values.ContainsKey(p) && !_skipped.ContainsKey(p)))
        {
            try
            {
                var secret = await _getSecretValue.HandleAsync(
                    new GetSecretValueRequest(path, _environment),
                    cancellationToken
                );
                if (secret.Kind == SecretKind.File)
                {
                    throw ApiException.BadRequest(TransformsTexts.SecretIsFile);
                }

                if (secret.Expiry is { } expiry && (expiry.IsExpired || expiry.IsExpiring))
                {
                    var name = secret.Source == SecretValueSource.Override ? $"{path} ({_environment})" : path;
                    var warning = SecretExpiries.WarningMessage(name, expiry, DateTimeOffset.UtcNow);
                    if (expiry.IsExpired && _failOnExpired)
                    {
                        throw ApiException.BadRequest(warning);
                    }

                    _expiryWarnings.Add(warning);
                }

                _values[path] = secret.Value ?? string.Empty;
            }
            catch (ApiException ex) when (_skipRevoked && ex.StatusCode == HttpStatusCode.Gone)
            {
                _skipped[path] = string.Format(CultureInfo.CurrentCulture, TransformsTexts.SecretSkipped, ex.Message);
            }
            catch (ApiException ex)
            {
                throw new SecretPlaceholderException(
                    string.Format(CultureInfo.CurrentCulture, TransformsTexts.SecretUnreadable, path, ex.Message),
                    ex
                );
            }
        }

        // a skipped placeholder stays as it is
        return PlaceholderRegex().Replace(text, m => _values.TryGetValue(GetPath(m), out var value) ? value : m.Value);
    }

    /// <summary>
    /// Replaces the placeholders in the values of step options, in place. They're replaced before the steps run so
    /// that the handlers escape the secret values (e.g. in JSON strings).
    /// </summary>
    /// <param name="options">The options of each step; null for a step without options.</param>
    /// <param name="cancellationToken">The cancellation token.</param>
    /// <exception cref="SecretPlaceholderException">A secret doesn't exist or can't be read.</exception>
    public async Task ReplaceInOptionsAsync(
        IEnumerable<Dictionary<string, string?>?> options,
        CancellationToken cancellationToken = default
    )
    {
        foreach (var stepOptions in options.OfType<Dictionary<string, string?>>())
        {
            foreach (var (key, value) in stepOptions.Where(o => o.Value != null).ToList())
            {
                stepOptions[key] = await ReplaceAsync(value!, cancellationToken);
            }
        }
    }

    private string GetPath(Match match)
    {
        var path = match.Groups["path"].Value.Trim().Trim('/');
        return !path.Contains('/') && _folderPath != null ? $"{_folderPath}/{path}" : path;
    }

    [GeneratedRegex(@"\$\{secret:(?<path>[^}]+)\}", RegexOptions.None, matchTimeoutMilliseconds: 1000)]
    private static partial Regex PlaceholderRegex();
}

public sealed class SecretPlaceholderException(string message, Exception innerException)
    : Exception(message, innerException);
