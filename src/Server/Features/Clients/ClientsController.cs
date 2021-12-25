using Credible.Server.Infrastructure;
using Credible.Shared.Models;
using Credible.Shared.Models.Clients;
using MediatR;
using Microsoft.AspNetCore.Authorization;

namespace Credible.Server.Features.Clients;

[Authorize(ServerGlobals.Policies.AdminScope)]
public class ClientsController : ApiController
{
    private readonly IMediator _mediator;

    public ClientsController(IMediator mediator)
    {
        _mediator = mediator;
    }

    [HttpPost("")]
    public async Task<CreateResponse> CreateAsync([FromBody] CreateRequest request, CancellationToken cancellationToken)
    {
        return await _mediator.Send(request, cancellationToken);
    }

    [HttpDelete("{id}")]
    public async Task DeleteAsync([FromRoute] string id, CancellationToken cancellationToken)
    {
        await _mediator.Send(new DeleteRequest(id), cancellationToken);
    }

    [HttpGet("")]
    public async Task<ListResponse<ListItem>> ListAsync([FromQuery] ListRequest<ListItem> request, CancellationToken cancellationToken)
    {
        return await _mediator.Send(request, cancellationToken);
    }

    [HttpPut("{id}/ResetSecret")]
    public async Task<ResetSecretResponse> ResetSecretAsync([FromRoute] string id, CancellationToken cancellationToken)
    {
        return await _mediator.Send(new ResetSecretRequest(id), cancellationToken);
    }

    [HttpPut("{id}")]
    public async Task UpdateAsync([FromRoute] string id, [FromBody] UpdateRequest request, CancellationToken cancellationToken)
    {
        if (id != request.Id)
        {
            throw ApiException.BadRequest();
        }

        await _mediator.Send(request, cancellationToken);
    }
}
