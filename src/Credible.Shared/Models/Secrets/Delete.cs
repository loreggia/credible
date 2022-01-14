using MediatR;

namespace Credible.Shared.Models.Secrets;

public record SecretDeleteRequest(Guid Uid) : IRequest;
