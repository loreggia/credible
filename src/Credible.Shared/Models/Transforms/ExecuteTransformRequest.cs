namespace Credible.Shared.Models.Transforms;

public record ExecuteTransformRequest(string UidOrName, string Input) : IRequest<ExecuteTransformResponse>;
