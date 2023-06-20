namespace Credible.Shared.Models.Transforms;

public record GetTransformResponse(Guid Uid, string Name, IEnumerable<GetTransformResponse.TransformStep> Steps)
{
    public sealed record TransformStep(Guid Uid, string Type, string? Name, Dictionary<string, string?>? Options);
}
