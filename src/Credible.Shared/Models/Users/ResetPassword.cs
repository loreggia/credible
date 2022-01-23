using MediatR;

namespace Credible.Shared.Models.Users;

public record ResetUserPasswordRequest(Guid Uid) : IRequest<ResetUserPasswordResponse>;

public record ResetUserPasswordResponse(Guid Uid, string Password);
