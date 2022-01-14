using MediatR;

namespace Credible.Shared.Models.Secrets;

public sealed record SecretUpdateRequest(Guid Uid, string Name, string? Value) : IRequest;
