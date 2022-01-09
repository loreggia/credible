using MediatR;

namespace Credible.Shared.Models.Users;

public record UpdateRequest(Guid Uid, string Email) : IRequest;
