using MediatR;

namespace Credible.Shared.Models.Secrets
{
    public record GetSecretFileRequest(Guid Uid) : IRequest<GetSecretFileResponse>;
}
