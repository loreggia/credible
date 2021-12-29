using MediatR;

namespace Credible.Shared.Models.Secrets;

public record DeleteRequest(Guid Uid) : IRequest;
