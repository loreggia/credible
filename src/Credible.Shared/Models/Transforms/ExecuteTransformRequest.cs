namespace Credible.Shared.Models.Transforms;

public record ExecuteTransformRequest(string Input, Guid? Uid, string? Name, IEnumerable<ExecuteTransformRequest.TransformStep> Steps) : IRequest<ExecuteTransformResponse>
{
    public sealed record TransformStep(Guid? Uid, string? Name, string Type, Dictionary<string, string?>? Options);
}
