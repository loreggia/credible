using Credible.Server.Infrastructure;
using Credible.Shared.Models;
using Credible.Shared.Models.Audit;
using Microsoft.AspNetCore.Authorization;

namespace Credible.Server.Features.Audit;

[Authorize(ServerGlobals.Policies.AdminScope)]
public class AuditController : ApiController
{
    [HttpGet("")]
    [ProducesResponseType(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    public async Task<ListResponse<AuditListItem>> GetListAsync(
        [FromQuery] AuditListRequest request,
        [FromServices] AuditList.Handler handler,
        CancellationToken cancellationToken
    )
    {
        return await handler.HandleAsync(request, cancellationToken);
    }

    [HttpGet("Users")]
    [ProducesResponseType(StatusCodes.Status200OK)]
    public async Task<List<AuditUser>> GetUsersAsync(
        [FromServices] AuditUsers.Handler handler,
        CancellationToken cancellationToken
    )
    {
        return await handler.HandleAsync(cancellationToken);
    }
}
