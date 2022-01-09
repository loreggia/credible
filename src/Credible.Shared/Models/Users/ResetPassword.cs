using MediatR;

namespace Credible.Shared.Models.Users;

public record ResetPasswordRequest(Guid Uid) : IRequest<ResetPasswordResponse>;

public record ResetPasswordResponse(Guid Uid, string Password);
