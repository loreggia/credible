using MediatR;

namespace Credible.Shared.Models.Secrets;

public record GetSecretRequest(Guid Uid) : IRequest<GetSecretResponse>;
