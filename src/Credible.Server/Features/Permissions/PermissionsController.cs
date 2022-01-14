using Credible.Server.Infrastructure;
using Credible.Shared.Models.Permissions;
using MediatR;

namespace Credible.Server.Features.Permissions;

public class PermissionsController : ApiController
{
    private readonly IMediator _mediator;

    public PermissionsController(IMediator mediator)
    {
        _mediator = mediator;
    }

    [HttpGet("Folder")]
    public async Task<PermissionListResponse> GetFolderPermissionsAsync([FromQuery] FolderPermissionListRequest request, CancellationToken cancellationToken)
    {
        return await _mediator.Send(request, cancellationToken);
    }
}
