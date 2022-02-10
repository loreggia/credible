using MediatR;

namespace Credible.Shared.Models.Secrets;

public record GetSecretRequest(string Path) : IRequest<GetSecretResponse>;
