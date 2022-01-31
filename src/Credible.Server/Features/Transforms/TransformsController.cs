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

    [HttpGet("")]
    public async Task<ListResponse<TransformListItem>> Get([FromQuery] ListRequest<TransformListItem> request, CancellationToken cancellationToken)
    {
        return await _mediator.Send(request, cancellationToken);
    }
}
