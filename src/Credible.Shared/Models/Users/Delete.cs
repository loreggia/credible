using MediatR;

namespace Credible.Shared.Models.Users;

public record DeleteUserRequest(Guid Uid) : IRequest;
