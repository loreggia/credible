using MediatR;

namespace Credible.Shared.Models.Users;

public record UserResetPasswordRequest(Guid Uid) : IRequest<UserResetPasswordResponse>;

public record UserResetPasswordResponse(Guid Uid, string Password);
