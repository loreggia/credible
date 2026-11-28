using Credible.Server.Infrastructure;
using Credible.Shared.Models;
using Credible.Shared.Models.Transforms;
using Microsoft.AspNetCore.Authorization;

namespace Credible.Server.Features.Transforms;

/// <summary>
/// Transforms are stored in folders: reading and executing one needs Read on its folder, changing it Write. They can
/// be listed and executed with the API scope (e.g. by CLI clients); reading their definitions and changing them needs
/// the admin scope (the admin UI). Secrets referenced by a transform are checked against the caller's folder
/// permissions when it's executed.
/// </summary>
public class TransformsController : ApiController
{
    [HttpPost("")]
    [Authorize(ServerGlobals.Policies.AdminScope)]
    public async Task<CreateTransformResponse> CreateAsync(
        [FromBody] CreateTransformRequest request,
        [FromServices] CreateTransform.Handler handler,
        CancellationToken cancellationToken
    )
    {
        return await handler.HandleAsync(request, cancellationToken);
    }

    [HttpDelete("{uid:guid}")]
    [Authorize(ServerGlobals.Policies.AdminScope)]
    public async Task DeleteAsync(
        [FromRoute] Guid uid,
        [FromServices] DeleteTransform.Handler handler,
        CancellationToken cancellationToken
    )
    {
        await handler.HandleAsync(new DeleteTransformRequest(uid), cancellationToken);
    }

    [HttpPost("ExecutePreview")]
    [Authorize(ServerGlobals.Policies.AdminScope)]
    public async Task<ExecuteTransformPreviewResponse> ExecuteAsync(
        [FromBody] ExecuteTransformPreviewRequest request,
        [FromServices] ExecuteTransformPreview.Handler handler,
        CancellationToken cancellationToken
    )
    {
        return await handler.HandleAsync(request, cancellationToken);
    }

    /// <summary>
    /// Executes a transform by its path, e.g. <c>Execute/Apps/Web/appsettings</c>.
    /// </summary>
    [HttpPost("Execute/{**path}")]
    public async Task<ExecuteTransformResponse> ExecuteByPathAsync(
        [FromRoute] string path,
        [FromBody] ExecuteTransformRequest request,
        [FromServices] ExecuteTransform.Handler handler,
        CancellationToken cancellationToken
    )
    {
        if (path.Trim('/') != request.UidOrName.Trim('/'))
        {
            throw ApiException.BadRequest();
        }

        return await handler.HandleAsync(request, cancellationToken);
    }

    /// <summary>
    /// Executes a transform by its uid, or by its name if it's the only one with that name the caller may read.
    /// </summary>
    [HttpPost("{uidOrName}/Execute")]
    public async Task<ExecuteTransformResponse> ExecuteAsync(
        [FromRoute] string uidOrName,
        [FromBody] ExecuteTransformRequest request,
        [FromServices] ExecuteTransform.Handler handler,
        CancellationToken cancellationToken
    )
    {
        if (uidOrName != request.UidOrName)
        {
            throw ApiException.BadRequest();
        }

        return await handler.HandleAsync(request, cancellationToken);
    }

    [HttpGet("{uid:guid}")]
    [Authorize(ServerGlobals.Policies.AdminScope)]
    public async Task<GetTransformResponse> GetAsync(
        [FromRoute] Guid uid,
        [FromServices] GetTransform.Handler handler,
        CancellationToken cancellationToken
    )
    {
        return await handler.HandleAsync(new GetTransformRequest(uid), cancellationToken);
    }

    [HttpGet("Handlers")]
    [Authorize(ServerGlobals.Policies.AdminScope)]
    public async Task<ListResponse<TransformHandlerListItem>> GetHandlersAsync(
        [FromServices] TransformHandlerList.Handler handler,
        CancellationToken cancellationToken
    )
    {
        return await handler.HandleAsync(new TransformHandlerListRequest(), cancellationToken);
    }

    [HttpGet("")]
    public async Task<ListResponse<TransformListItem>> GetListAsync(
        [FromQuery] TransformListRequest request,
        [FromServices] TransformList.Handler handler,
        CancellationToken cancellationToken
    )
    {
        return await handler.HandleAsync(request, cancellationToken);
    }

    [HttpPut("{uid:guid}")]
    [Authorize(ServerGlobals.Policies.AdminScope)]
    public async Task<UpdateTransformResponse> UpdateAsync(
        [FromRoute] Guid uid,
        [FromBody] UpdateTransformRequest request,
        [FromServices] UpdateTransform.Handler handler,
        CancellationToken cancellationToken
    )
    {
        if (uid != request.Uid)
        {
            throw ApiException.BadRequest();
        }

        return await handler.HandleAsync(request, cancellationToken);
    }
}
