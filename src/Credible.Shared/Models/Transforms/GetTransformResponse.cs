namespace Credible.Shared.Models.Transforms;

public record GetTransformResponse(Guid Uid, string Name, IReadOnlyList<GetTransformResponse.TransformStep> Steps)
{
    public sealed record TransformStep(
        Guid Uid,
        string Type,
        string? Name,
        IReadOnlyDictionary<string, string?>? Options
    );
}
