using MediatR;

namespace Credible.Shared.Models.Transforms;

public record DeleteTransformRequest(Guid Uid) : IRequest;
