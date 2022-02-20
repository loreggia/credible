using MediatR;

namespace Credible.Shared.Models.Secrets
{
    public record GetSecretValueRequest(string Path) : IRequest<GetSecretValueResponse>;
}
