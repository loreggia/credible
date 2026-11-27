using Credible.Server.Infrastructure;
using Credible.Shared.Models;
using Credible.Shared.Models.Roles;
using Microsoft.AspNetCore.Authorization;

namespace Credible.Server.Features.Roles;

/// <summary>
/// Roles grant levels on the areas of the admin UI. Only administrators can change them; users who can manage users
/// or groups can list them to assign them.
/// </summary>
[Authorize(ServerGlobals.Policies.AdminScope)]
public class RolesController : ApiController
{
    [HttpPost("")]
    public async Task<CreateRoleResponse> CreateAsync(
        [FromBody] CreateRoleRequest request,
        [FromServices] CreateRole.Handler handler,
        CancellationToken cancellationToken
    )
    {
        return await handler.HandleAsync(request, cancellationToken);
    }

    [HttpDelete("{uid:guid}")]
    public async Task DeleteAsync(
        [FromRoute] Guid uid,
        [FromServices] DeleteRole.Handler handler,
        CancellationToken cancellationToken
    )
    {
        await handler.HandleAsync(new DeleteRoleRequest(uid), cancellationToken);
    }

    [HttpGet("{uid:guid}")]
    public async Task<RoleDetailResponse> GetDetailAsync(
        [FromRoute] Guid uid,
        [FromServices] RoleDetail.Handler handler,
        CancellationToken cancellationToken
    )
    {
        return await handler.HandleAsync(new RoleDetailRequest(uid), cancellationToken);
    }

    [HttpGet("")]
    public async Task<ListResponse<RoleListItem>> GetListAsync(
        [FromQuery] RoleListRequest request,
        [FromServices] RoleList.Handler handler,
        CancellationToken cancellationToken
    )
    {
        return await handler.HandleAsync(request, cancellationToken);
    }

    [HttpPut("{uid:guid}")]
    public async Task UpdateAsync(
        [FromRoute] Guid uid,
        [FromBody] UpdateRoleRequest request,
        [FromServices] UpdateRole.Handler handler,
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
