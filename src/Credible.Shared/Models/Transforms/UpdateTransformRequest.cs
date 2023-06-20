namespace Credible.Shared.Models.Transforms;

public record UpdateTransformRequest(Guid Uid, string Name, IEnumerable<UpdateTransformRequest.TransformStep> Steps) : IRequest<UpdateTransformResponse>
{
    public sealed record TransformStep(Guid? Uid, string Name, string Type, Dictionary<string, string?>? Options);
}
