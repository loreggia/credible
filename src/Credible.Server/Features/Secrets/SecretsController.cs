using Credible.Server.Infrastructure;
using Credible.Shared.Models;
using Credible.Shared.Models.Secrets;
using MediatR;

namespace Credible.Server.Features.Secrets;

public class SecretsController : ApiController
{
    private readonly IMediator _mediator;

    public SecretsController(IMediator mediator)
    {
        _mediator = mediator;
    }

    [HttpPost]
    public async Task<CreateResponse> CreateAsync([FromBody] CreateRequest request, CancellationToken cancellationToken)
    {
        return await _mediator.Send(request, cancellationToken);
    }

    [HttpDelete("{uid:guid}")]
    public async Task DeleteAsync([FromRoute] Guid uid, CancellationToken cancellationToken)
    {
        await _mediator.Send(new DeleteRequest(uid), cancellationToken);
    }

    [HttpGet("{folderUid:guid}")]
    public async Task<ListResponse<ListItem>> ListSecretsAsync([FromRoute] Guid folderUid, [FromQuery] ListRequest<ListItem> request, CancellationToken cancellationToken)
    {
        return await _mediator.Send(new ListRequest(folderUid, request), cancellationToken);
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
