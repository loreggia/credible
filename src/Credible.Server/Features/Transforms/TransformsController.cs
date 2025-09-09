using Credible.Server.Infrastructure;
using Credible.Shared.Models;
using Credible.Shared.Models.Transforms;
using MediatR;

namespace Credible.Server.Features.Transforms;

public class TransformsController : ApiController
{
    private readonly IMediator _mediator;

    public TransformsController(IMediator mediator)
    {
        _mediator = mediator;
    }

    [HttpPost("")]
    public async Task<CreateTransformResponse> CreateAsync([FromBody] CreateTransformRequest request, CancellationToken cancellationToken)
    {
        return await _mediator.Send(request, cancellationToken);
    }

    [HttpDelete("{uid:guid}")]
    public async Task DeleteAsync([FromRoute] Guid uid, CancellationToken cancellationToken)
    {
        await _mediator.Send(new DeleteTransformRequest(uid), cancellationToken);
    }

    [HttpPost("ExecutePreview")]
    public async Task<ExecuteTransformPreviewResponse> ExecuteAsync([FromBody] ExecuteTransformPreviewRequest request, CancellationToken cancellationToken)
    {
        return await _mediator.Send(request, cancellationToken);
    }

    [HttpPost("{uidOrName}/Execute")]
    public async Task<ExecuteTransformResponse> ExecuteAsync([FromRoute] string uidOrName, [FromBody] ExecuteTransformRequest request, CancellationToken cancellationToken)
    {
        return await _mediator.Send(request, cancellationToken);
    }

    [HttpGet("{uid:guid}")]
    public async Task<GetTransformResponse> GetAsync([FromRoute] Guid uid, CancellationToken cancellationToken)
    {
        return await _mediator.Send(new GetTransformRequest(uid), cancellationToken);
    }

    [HttpGet("Handlers")]
    public async Task<ListResponse<TransformHandlerListItem>> GetHandlersAsync(CancellationToken cancellationToken)
    {
        return await _mediator.Send(new TransformHandlerListRequest(), cancellationToken);
    }

    [HttpGet("")]
    public async Task<ListResponse<TransformListItem>> GetListAsync([FromQuery] TransformListRequest request, CancellationToken cancellationToken)
    {
        return await _mediator.Send(request, cancellationToken);
    }

    [HttpPut("{uid:guid}")]
    public async Task<UpdateTransformResponse> UpdateAsync([FromRoute] Guid uid, [FromBody] UpdateTransformRequest request, CancellationToken cancellationToken)
    {
        if (uid != request.Uid)
        {
            throw ApiException.BadRequest();
        }

        return await _mediator.Send(request, cancellationToken);
    }
}
