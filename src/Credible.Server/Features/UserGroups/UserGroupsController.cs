using Credible.Server.Infrastructure;
using Credible.Shared.Models;
using Credible.Shared.Models.UserGroups;
using Microsoft.AspNetCore.Authorization;

namespace Credible.Server.Features.UserGroups;

[Authorize(ServerGlobals.Policies.AdminScope)]
public class UserGroupsController : ApiController
{
    [HttpPost("")]
    public async Task<CreateUserGroupResponse> CreateAsync(
        [FromBody] CreateUserGroupRequest request,
        [FromServices] CreateUserGroup.Handler handler,
        CancellationToken cancellationToken
    )
    {
        return await handler.HandleAsync(request, cancellationToken);
    }

    [HttpDelete("{uid:guid}")]
    public async Task DeleteAsync(
        [FromRoute] Guid uid,
        [FromServices] DeleteUserGroup.Handler handler,
        CancellationToken cancellationToken
    )
    {
        await handler.HandleAsync(new DeleteUserGroupRequest(uid), cancellationToken);
    }

    [HttpGet("{uid:guid}")]
    public async Task<UserGroupDetailResponse> GetDetailAsync(
        [FromRoute] Guid uid,
        [FromServices] UserGroupDetail.Handler handler,
        CancellationToken cancellationToken
    )
    {
        var request = new UserGroupDetailRequest(uid);
        return await handler.HandleAsync(request, cancellationToken);
    }

    [HttpGet("")]
    public async Task<ListResponse<UserGroupListItem>> GetListAsync(
        [FromQuery] UserGroupListRequest request,
        [FromServices] UserGroupList.Handler handler,
        CancellationToken cancellationToken
    )
    {
        return await handler.HandleAsync(request, cancellationToken);
    }

    [HttpPut("{uid:guid}")]
    public async Task UpdateAsync(
        [FromRoute] Guid uid,
        [FromBody] UpdateUserGroupRequest request,
        [FromServices] UpdateUserGroup.Handler handler,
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
