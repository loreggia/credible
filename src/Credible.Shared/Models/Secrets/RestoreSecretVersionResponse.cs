namespace Credible.Shared.Models.Secrets;

/// <summary>
/// The restored value.
/// </summary>
/// <param name="Version">The number of the new version that holds the restored value.</param>
public sealed record RestoreSecretVersionResponse(int Version);
