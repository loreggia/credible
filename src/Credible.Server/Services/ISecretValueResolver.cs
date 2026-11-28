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
    /// Resolves the value of a secret.
    /// </summary>
    /// <param name="secretId">The secret's id.</param>
    /// <param name="environmentId">The environment's id, or null for the default value.</param>
    /// <param name="cancellationToken">The cancellation token.</param>
    /// <returns>The value and where it comes from; a null value with <see cref="SecretValueSource.None"/> if the
    /// secret has neither an override nor a default.</returns>
    Task<ResolvedSecretValue> ResolveAsync(
        long secretId,
        long? environmentId,
        CancellationToken cancellationToken = default
    );
}

/// <summary>
/// A resolved secret value.
/// </summary>
/// <param name="Value">The value, or null if there is none.</param>
/// <param name="Source">Where the value comes from.</param>
public sealed record ResolvedSecretValue(string? Value, SecretValueSource Source);
