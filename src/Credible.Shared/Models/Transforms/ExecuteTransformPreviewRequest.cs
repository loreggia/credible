namespace Credible.Shared.Models.Transforms;

public record ExecuteTransformPreviewRequest(string Input, IEnumerable<ExecuteTransformPreviewRequest.TransformPreviewStep> Steps) : IRequest<ExecuteTransformPreviewResponse>
{
    public sealed record TransformPreviewStep(string Type, Dictionary<string, string?> Options);
}
