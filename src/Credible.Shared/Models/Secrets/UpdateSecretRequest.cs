using MediatR;

namespace Credible.Shared.Models.Secrets;

public sealed record UpdateSecretRequest(Guid Uid, string Name, string? Value, IEnumerable<Guid>? DeletedFiles) : IRequest;
