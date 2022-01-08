using MediatR;

namespace Credible.Shared.Models.Users;

public record UpdateRequest(Guid Uid, string Name, string Email) : IRequest;
