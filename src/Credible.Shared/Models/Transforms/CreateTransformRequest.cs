using MediatR;

namespace Credible.Shared.Models.Transforms;

public record CreateTransformRequest(string Name) : IRequest<CreateTransformResponse>;
