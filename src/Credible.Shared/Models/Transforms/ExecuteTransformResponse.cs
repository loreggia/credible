using Credible.Shared.Transport;

namespace Credible.Shared.Models.Transforms;

/// <summary>
/// The result of a transform.
/// </summary>
/// <param name="Success">Whether it ran; if not, <paramref name="Output"/> says why.</param>
/// <param name="Output">The transformed content, or the error.</param>
public record ExecuteTransformResponse(bool Success, [property: Sensitive] string Output)
{
    /// <summary>
    /// What the caller should know although the transform ran, e.g. which revoked secrets were skipped.
    /// </summary>
    public IReadOnlyList<string> Warnings { get; init; } = [];
}
