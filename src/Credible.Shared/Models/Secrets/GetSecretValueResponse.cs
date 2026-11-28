namespace Credible.Shared.Models.Secrets;

/// <summary>
/// The value of a secret for an environment.
/// </summary>
/// <param name="Uid">The secret's uid.</param>
/// <param name="Name">The secret's name.</param>
/// <param name="Value">The value, or null if the secret has none for the environment.</param>
/// <param name="Source">Whether the value is the default or overridden for the environment.</param>
public record GetSecretValueResponse(
    Guid Uid,
    string Name,
    string? Value,
    SecretValueSource Source = SecretValueSource.Default
);
