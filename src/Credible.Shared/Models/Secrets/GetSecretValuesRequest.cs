namespace Credible.Shared.Models.Secrets;

/// <summary>
/// Reads the values of several secrets at once, e.g. everything a project's <c>credible.json</c> lists. Each secret is
/// read like with <see cref="GetSecretValueRequest"/>; one that can't be read gets an error instead of failing the
/// request.
/// </summary>
/// <param name="Secrets">The secrets to read.</param>
/// <param name="Environment">The environment whose values are read (an override if there is one, else the default
/// value), or null for the default values.</param>
public record GetSecretValuesRequest(IReadOnlyList<SecretValueReference> Secrets, string? Environment = null)
{
    /// <summary>
    /// The most secrets one request can read.
    /// </summary>
    public const int MaxSecrets = 500;
}

/// <summary>
/// A secret to read with <see cref="GetSecretValuesRequest"/>.
/// </summary>
/// <param name="Path">The secret's path, <c>Folder/Sub/Name</c>.</param>
/// <param name="Version">A version of the value instead of the current one, or null.</param>
public record SecretValueReference(string Path, int? Version = null);
