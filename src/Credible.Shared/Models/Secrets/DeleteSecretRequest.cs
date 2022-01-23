using MediatR;

namespace Credible.Shared.Models.Secrets;

public record DeleteSecretRequest(Guid Uid) : IRequest;
