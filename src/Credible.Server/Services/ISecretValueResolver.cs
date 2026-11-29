using Credible.Server.DataAccess.Entities;
using Credible.Shared.Models.Secrets;

namespace Credible.Server.Services;

/// <summary>
/// Resolves the value of a secret for an environment: the value overridden for the environment if there is one, else
/// the default value. Permissions are not checked here.
/// </summary>
public interface ISecretValueResolver
{
    /// <summary>
    /// Finds an environment by its name, ignoring case.
    /// </summary>
    /// <param name="name">The environment's name, or null (or empty) for the default values.</param>
    /// <param name="cancellationToken">The cancellation token.</param>
    /// <returns>The environment, or null if no name was given.</returns>
    /// <exception cref="Infrastructure.ApiException">Not found: no environment has the name.</exception>
    Task<EnvironmentEntity?> FindEnvironmentAsync(string? name, CancellationToken cancellationToken = default);

    /// <summary>
    /// Resolves the value of a secret, without the content of a file.
    /// </summary>
    /// <param name="secretId">The secret's id.</param>
    /// <param name="environmentId">The environment's id, or null for the default value.</param>
    /// <param name="cancellationToken">The cancellation token.</param>
    /// <returns>The value and where it comes from; <see cref="SecretValueSource.None"/> if the secret has neither an
    /// override nor a default.</returns>
    Task<ResolvedSecretValue> ResolveAsync(
        long secretId,
        long? environmentId,
        CancellationToken cancellationToken = default
    );

    /// <summary>
    /// Resolves the file of a file secret, with its content.
    /// </summary>
    /// <param name="secretId">The secret's id.</param>
    /// <param name="environmentId">The environment's id, or null for the default file.</param>
    /// <param name="cancellationToken">The cancellation token.</param>
    /// <returns>The file, or null if the secret has neither an override with a file nor a default file.</returns>
    Task<ResolvedSecretFile?> ResolveFileAsync(
        long secretId,
        long? environmentId,
        CancellationToken cancellationToken = default
    );
}

/// <summary>
/// A resolved secret value.
/// </summary>
/// <param name="Value">The value of a value secret, or null.</param>
/// <param name="Source">Where the value comes from; <see cref="SecretValueSource.None"/> if there is none.</param>
/// <param name="File">The file of a file secret, without its content.</param>
/// <param name="Version">The number of the value's version; 0 if there's no value.</param>
/// <param name="Revocation">The value's revocation, or null if it isn't revoked.</param>
/// <param name="ExpiresAt">When the value expires, or null if it doesn't.</param>
public sealed record ResolvedSecretValue(
    string? Value,
    SecretValueSource Source,
    SecretFileInfo? File = null,
    int Version = 0,
    SecretRevocation? Revocation = null,
    DateTimeOffset? ExpiresAt = null
);

/// <summary>
/// A resolved file of a file secret.
/// </summary>
/// <param name="FileName">The file's name.</param>
/// <param name="ContentType">The file's media type.</param>
/// <param name="Content">The file's content.</param>
/// <param name="IsRevoked">Whether the file is revoked.</param>
/// <param name="ExpiresAt">When the file expires, or null if it doesn't.</param>
public sealed record ResolvedSecretFile(
    string FileName,
    string ContentType,
    byte[] Content,
    bool IsRevoked = false,
    DateTimeOffset? ExpiresAt = null
);
