using Credible.Server.Infrastructure;
using Credible.Shared.Models;
using Credible.Shared.Models.Folders;
using Credible.Shared.Models.Permissions;
using MediatR;

namespace Credible.Server.Features.Folders;

public class FoldersController : ApiController
{
    private readonly IMediator _mediator;

    public FoldersController(IMediator mediator)
    {
        _mediator = mediator;
    }

    [HttpPost("")]
    public async Task<CreateFolderResponse> CreateAsync([FromBody] CreateFolderRequest request, CancellationToken cancellationToken)
    {
        return await _mediator.Send(request, cancellationToken);
    }

    [HttpDelete("{uid:guid}")]
    public async Task DeleteAsync([FromRoute] Guid uid, CancellationToken cancellationToken)
    {
        await _mediator.Send(new DeleteFolderRequest(uid), cancellationToken);
    }

    [HttpGet("")]
    public async Task<ListResponse<FolderListItem>> GetListAsync([FromQuery] FolderListRequest request)
    {
        return await _mediator.Send(request);
    }

    [HttpGet("{uid:guid}/Permissions")]
    public async Task<ListResponse<PermissionListItem>> GetPermissionsAsync([FromQuery] FolderPermissionListRequest request, CancellationToken cancellationToken)
    {
        return await _mediator.Send(request, cancellationToken);
    }

    [HttpPut("{uid:guid}")]
    public async Task UpdateAsync([FromRoute] Guid uid, [FromBody] UpdateFolderRequest request, CancellationToken cancellationToken)
    {
        if (uid != request.Uid)
        {
            throw ApiException.BadRequest();
        }

        await _mediator.Send(request, cancellationToken);
    }

    [HttpPut("{uid:guid}/Permissions")]
    public async Task UpdatePermissionsAsync([FromRoute] Guid uid, [FromBody] UpdateFolderPermissionsRequest request, CancellationToken cancellationToken)
    {
        if (uid != request.Uid)
        {
            throw ApiException.BadRequest();
        }

        await _mediator.Send(request, cancellationToken);
    }
}
