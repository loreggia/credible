using Credible.Server.Infrastructure;
using Credible.Shared.Models;
using Credible.Shared.Models.Audit;
using MediatR;
using Microsoft.AspNetCore.Authorization;

namespace Credible.Server.Features.Audit;

[Authorize(ServerGlobals.Policies.AdminRole)]
public class AuditController : ApiController
{
    private readonly IMediator _mediator;

    public AuditController(IMediator mediator)
    {
        _mediator = mediator;
    }

    [HttpGet("")]
    [ProducesResponseType(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    public async Task<ListResponse<AuditListItem>> GetListAsync([FromQuery] AuditListRequest request, CancellationToken cancellationToken)
    {
        return await _mediator.Send(request, cancellationToken);
    }
}
