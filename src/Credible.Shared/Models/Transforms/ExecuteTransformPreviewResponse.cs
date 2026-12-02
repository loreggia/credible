using Credible.Shared.Transport;

namespace Credible.Shared.Models.Transforms;

public record ExecuteTransformPreviewResponse(bool Success, [property: Sensitive] string Output);
