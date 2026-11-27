using Credible.Server.Infrastructure;
using Credible.Shared.Models;
using Credible.Shared.Models.Users;
using Microsoft.AspNetCore.Authorization;

namespace Credible.Server.Features.Users;

[Authorize(ServerGlobals.Policies.AdminScope)]
public class UsersController : ApiController
{
    [HttpPost("")]
    public async Task<CreateUserResponse> CreateAsync(
        [FromBody] CreateUserRequest request,
        [FromServices] CreateUser.Handler handler,
        CancellationToken cancellationToken
    )
    {
        return await handler.HandleAsync(request, cancellationToken);
    }

    [HttpDelete("{uid:guid}")]
    public async Task DeleteAsync(
        [FromRoute] Guid uid,
        [FromServices] DeleteUser.Handler handler,
        CancellationToken cancellationToken
    )
    {
        await handler.HandleAsync(new DeleteUserRequest(uid), cancellationToken);
    }

    [HttpGet("{uid:guid}")]
    public async Task<UserDetailResponse> GetDetailAsync(
        [FromRoute] Guid uid,
        [FromServices] UserDetail.Handler handler,
        CancellationToken cancellationToken
    )
    {
        var request = new UserDetailRequest(uid);
        return await handler.HandleAsync(request, cancellationToken);
    }

    [HttpGet("")]
    public async Task<ListResponse<UserListItem>> GetListAsync(
        [FromQuery] UserListRequest request,
        [FromServices] UserList.Handler handler,
        CancellationToken cancellationToken
    )
    {
        return await handler.HandleAsync(request, cancellationToken);
    }

    [HttpPut("{uid:guid}/ResetPassword")]
    public async Task<ResetUserPasswordResponse> ResetPasswordAsync(
        [FromRoute] Guid uid,
        [FromServices] ResetUserPassword.Handler handler,
        CancellationToken cancellationToken,
        [FromQuery] bool generatePassword = false
    )
    {
        var request = new ResetUserPasswordRequest(uid, generatePassword);
        return await handler.HandleAsync(request, cancellationToken);
    }

    [HttpPut("{uid:guid}")]
    public async Task UpdateAsync(
        [FromRoute] Guid uid,
        [FromBody] UpdateUserRequest request,
        [FromServices] UpdateUser.Handler handler,
        CancellationToken cancellationToken
    )
    {
        if (uid != request.Uid)
        {
            throw ApiException.BadRequest();
        }

        await handler.HandleAsync(request, cancellationToken);
    }
}
