using Credible.Server.Infrastructure;
using Credible.Shared.Models;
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

    [HttpGet("Objects")]
    public async Task<ListResponse<ObjectListItem>> GetObjectsAsync([FromQuery] ListRequest<ObjectListItem> request, CancellationToken cancellationToken)
    {
        return await _mediator.Send(request, cancellationToken);
    }

    [HttpGet("")]
    public async Task<PermissionListResponse> GetPermissionsAsync([FromQuery] PermissionListRequest request, CancellationToken cancellationToken)
    {
        return await _mediator.Send(request, cancellationToken);
    }
}
