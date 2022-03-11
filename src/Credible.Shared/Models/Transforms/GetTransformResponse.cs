namespace Credible.Shared.Models.Transforms;

public record GetTransformResponse(Guid Uid, string Name, IEnumerable<TransformStep> Steps);

public sealed record TransformStep(Guid Uid, string Type, string? Name);
