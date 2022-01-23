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
    public async Task<CreateClientResponse> CreateAsync([FromBody] CreateClientRequest request, CancellationToken cancellationToken)
    {
        return await _mediator.Send(request, cancellationToken);
    }

    [HttpDelete("{id}")]
    public async Task DeleteAsync([FromRoute] string id, CancellationToken cancellationToken)
    {
        await _mediator.Send(new DeleteClientRequest(id), cancellationToken);
    }

    [HttpGet("")]
    public async Task<ListResponse<ClientListItem>> ListAsync([FromQuery] ListRequest<ClientListItem> request, CancellationToken cancellationToken)
    {
        return await _mediator.Send(request, cancellationToken);
    }

    [HttpPut("{id}/ResetSecret")]
    public async Task<ResetClientSecretResponse> ResetSecretAsync([FromRoute] string id, CancellationToken cancellationToken)
    {
        return await _mediator.Send(new ResetClientSecretRequest(id), cancellationToken);
    }

    [HttpPut("{id}")]
    public async Task UpdateAsync([FromRoute] string id, [FromBody] UpdateClientRequest request, CancellationToken cancellationToken)
    {
        if (id != request.Id)
        {
            throw ApiException.BadRequest();
        }

        await _mediator.Send(request, cancellationToken);
    }
}
