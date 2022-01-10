using Credible.Server.Infrastructure;
using Credible.Shared.Models;
using Credible.Shared.Models.UserGroups;
using MediatR;
using Microsoft.AspNetCore.Authorization;

namespace Credible.Server.Features.UserGroups;

[Authorize(ServerGlobals.Policies.AdminRole)]
public class UserGroupsController : ApiController
{
    private readonly IMediator _mediator;

    public UserGroupsController(IMediator mediator)
    {
        _mediator = mediator;
    }

    [HttpPost("")]
    public async Task<CreateResponse> CreateAsync([FromBody] CreateRequest request, CancellationToken cancellationToken)
    {
        return await _mediator.Send(request, cancellationToken);
    }

    [HttpDelete("{uid:guid}")]
    public async Task DeleteAsync([FromRoute] Guid uid, CancellationToken cancellationToken)
    {
        await _mediator.Send(new DeleteRequest(uid), cancellationToken);
    }

    [HttpGet("{uid:guid}")]
    public async Task<DetailResponse> GetDetailAsync([FromRoute] Guid uid, CancellationToken cancellationToken)
    {
        var request = new DetailRequest(uid);
        return await _mediator.Send(request, cancellationToken);
    }

    [HttpGet("")]
    public async Task<ListResponse<ListItem>> GetListAsync()
    {
        return await _mediator.Send(new ListRequest<ListItem>());
    }

    [HttpPut("{uid:guid}")]
    public async Task UpdateAsync([FromRoute] Guid uid, [FromBody] UpdateRequest request, CancellationToken cancellationToken)
    {
        if (uid != request.Uid)
        {
            throw ApiException.BadRequest();
        }

        await _mediator.Send(request, cancellationToken);
    }
}
