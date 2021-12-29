using MediatR;

namespace Credible.Shared.Models.Secrets;

public sealed record UpdateRequest(Guid Uid, string Name, string? Value) : IRequest;
