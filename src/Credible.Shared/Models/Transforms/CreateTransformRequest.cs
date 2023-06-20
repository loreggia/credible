namespace Credible.Shared.Models.Transforms;

public sealed record CreateTransformRequest(string Name, IEnumerable<CreateTransformRequest.TransformStep> Steps) : IRequest<CreateTransformResponse>
{
    public sealed record TransformStep(string Name, string Type, Dictionary<string, string?>? Options);
}
