using Credible.Server.Infrastructure;
using Credible.Shared.Models;
using Credible.Shared.Models.Environments;
using Microsoft.AspNetCore.Authorization;

namespace Credible.Server.Features.Environments;

/// <summary>
/// Environments can be listed with the API scope (e.g. by CLI clients). Changing them needs the admin scope and Write
/// on the Environments area.
/// </summary>
public class EnvironmentsController : ApiController
{
    [HttpPost("")]
    [Authorize(ServerGlobals.Policies.AdminScope)]
    public async Task<CreateEnvironmentResponse> CreateAsync(
        [FromBody] CreateEnvironmentRequest request,
        [FromServices] CreateEnvironment.Handler handler,
        CancellationToken cancellationToken
    )
    {
        return await handler.HandleAsync(request, cancellationToken);
    }

    [HttpDelete("{uid:guid}")]
    [Authorize(ServerGlobals.Policies.AdminScope)]
    public async Task DeleteAsync(
        [FromRoute] Guid uid,
        [FromQuery] bool force,
        [FromServices] DeleteEnvironment.Handler handler,
        CancellationToken cancellationToken
    )
    {
        await handler.HandleAsync(new DeleteEnvironmentRequest(uid, force), cancellationToken);
    }

    [HttpGet("")]
    public async Task<ListResponse<EnvironmentListItem>> GetListAsync(
        [FromQuery] EnvironmentListRequest request,
        [FromServices] EnvironmentList.Handler handler,
        CancellationToken cancellationToken
    )
    {
        return await handler.HandleAsync(request, cancellationToken);
    }

    [HttpPost("{uid:guid}/Move")]
    [Authorize(ServerGlobals.Policies.AdminScope)]
    public async Task MoveAsync(
        [FromRoute] Guid uid,
        [FromBody] MoveEnvironmentRequest request,
        [FromServices] MoveEnvironment.Handler handler,
        CancellationToken cancellationToken
    )
    {
        if (uid != request.Uid)
        {
            throw ApiException.BadRequest();
        }

        await handler.HandleAsync(request, cancellationToken);
    }

    [HttpPut("{uid:guid}")]
    [Authorize(ServerGlobals.Policies.AdminScope)]
    public async Task UpdateAsync(
        [FromRoute] Guid uid,
        [FromBody] UpdateEnvironmentRequest request,
        [FromServices] UpdateEnvironment.Handler handler,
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
