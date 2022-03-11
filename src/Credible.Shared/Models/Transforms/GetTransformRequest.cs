using MediatR;

namespace Credible.Shared.Models.Transforms;

public record GetTransformRequest(Guid Uid) : IRequest<GetTransformResponse>;
