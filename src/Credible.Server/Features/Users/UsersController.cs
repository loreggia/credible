using Credible.Server.Infrastructure;
using Credible.Shared.Models;
using Credible.Shared.Models.Users;
using MediatR;
using Microsoft.AspNetCore.Authorization;

namespace Credible.Server.Features.Users;

[Authorize(ServerGlobals.Policies.AdminRole)]
public class UsersController : ApiController
{
    private readonly IMediator _mediator;

    public UsersController(IMediator mediator)
    {
        _mediator = mediator;
    }

    [HttpPost("")]
    public async Task<UserCreateResponse> CreateAsync([FromBody] UserCreateRequest request, CancellationToken cancellationToken)
    {
        return await _mediator.Send(request, cancellationToken);
    }

    [HttpDelete("{uid:guid}")]
    public async Task DeleteAsync([FromRoute] Guid uid, CancellationToken cancellationToken)
    {
        await _mediator.Send(new UserDeleteRequest(uid), cancellationToken);
    }

    [HttpGet("{uid:guid}")]
    public async Task<UserDetailResponse> GetDetailAsync([FromRoute] Guid uid, CancellationToken cancellationToken)
    {
        var request = new UserDetailRequest(uid);
        return await _mediator.Send(request, cancellationToken);
    }

    [HttpGet("")]
    public async Task<ListResponse<UserListItem>> GetListAsync(CancellationToken cancellationToken)
    {
        return await _mediator.Send(new ListRequest<UserListItem>(), cancellationToken);
    }

    [HttpPut("{uid:guid}/ResetPassword")]
    public async Task<UserResetPasswordResponse> ResetPasswordAsync([FromRoute] Guid uid, CancellationToken cancellationToken)
    {
        var request = new UserResetPasswordRequest(uid);
        return await _mediator.Send(request, cancellationToken);
    }

    [HttpPut("{uid:guid}")]
    public async Task UpdateAsync([FromRoute] Guid uid, [FromBody] UserUpdateRequest request, CancellationToken cancellationToken)
    {
        if (uid != request.Uid)
        {
            throw ApiException.BadRequest();
        }

        await _mediator.Send(request, cancellationToken);
    }
}
