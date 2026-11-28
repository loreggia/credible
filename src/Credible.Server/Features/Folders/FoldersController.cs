using Credible.Server.Infrastructure;
using Credible.Shared.Models;
using Credible.Shared.Models.Folders;
using Credible.Shared.Models.Permissions;

namespace Credible.Server.Features.Folders;

public class FoldersController : ApiController
{
    [HttpPost("")]
    public async Task<CreateFolderResponse> CreateAsync(
        [FromBody] CreateFolderRequest request,
        [FromServices] CreateFolder.Handler handler,
        CancellationToken cancellationToken
    )
    {
        return await handler.HandleAsync(request, cancellationToken);
    }

    [HttpDelete("{uid:guid}")]
    public async Task DeleteAsync(
        [FromRoute] Guid uid,
        [FromServices] DeleteFolder.Handler handler,
        CancellationToken cancellationToken
    )
    {
        await handler.HandleAsync(new DeleteFolderRequest(uid), cancellationToken);
    }

    [HttpGet("")]
    public async Task<ListResponse<FolderListItem>> GetListAsync(
        [FromQuery] FolderListRequest request,
        [FromServices] FolderList.Handler handler,
        CancellationToken cancellationToken
    )
    {
        return await handler.HandleAsync(request, cancellationToken);
    }

    /// <summary>
    /// Lists the secrets and transforms of a folder together.
    /// </summary>
    [HttpGet("Items")]
    public async Task<ListResponse<FolderItem>> GetItemsAsync(
        [FromQuery] FolderItemListRequest request,
        [FromServices] FolderItemList.Handler handler,
        CancellationToken cancellationToken
    )
    {
        return await handler.HandleAsync(request, cancellationToken);
    }

    [HttpGet("{uid:guid}/Permissions")]
    public async Task<ListResponse<PermissionListItem>> GetPermissionsAsync(
        [FromQuery] FolderPermissionListRequest request,
        [FromServices] PermissionList.Handler handler,
        CancellationToken cancellationToken
    )
    {
        return await handler.HandleAsync(request, cancellationToken);
    }

    [HttpPut("{uid:guid}")]
    public async Task UpdateAsync(
        [FromRoute] Guid uid,
        [FromBody] UpdateFolderRequest request,
        [FromServices] UpdateFolder.Handler handler,
        CancellationToken cancellationToken
    )
    {
        if (uid != request.Uid)
        {
            throw ApiException.BadRequest();
        }

        await handler.HandleAsync(request, cancellationToken);
    }

    [HttpPut("{uid:guid}/Permissions")]
    public async Task UpdatePermissionsAsync(
        [FromRoute] Guid uid,
        [FromBody] UpdateFolderPermissionsRequest request,
        [FromServices] UpdatePermissions.Handler handler,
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
