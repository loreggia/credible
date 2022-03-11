using MediatR;

namespace Credible.Shared.Models.Transforms;

public record UpdateTransformRequest(Guid Uid, string Name) : IRequest<UpdateTransformResponse>;
