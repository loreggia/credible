using Credible.Server.Infrastructure;
using Credible.Shared.Models;
using Credible.Shared.Models.Clients;
using Microsoft.AspNetCore.Authorization;

namespace Credible.Server.Features.Clients;

[Authorize(ServerGlobals.Policies.AdminScope)]
public class ClientsController : ApiController
{
    [HttpPost("")]
    public async Task<CreateClientResponse> CreateAsync(
        [FromBody] CreateClientRequest request,
        [FromServices] CreateClient.Handler handler,
        CancellationToken cancellationToken
    )
    {
        return await handler.HandleAsync(request, cancellationToken);
    }

    [HttpDelete("{id}")]
    public async Task DeleteAsync(
        [FromRoute] string id,
        [FromServices] DeleteClient.Handler handler,
        CancellationToken cancellationToken
    )
    {
        await handler.HandleAsync(new DeleteClientRequest(id), cancellationToken);
    }

    [HttpGet("")]
    public async Task<ListResponse<ClientListItem>> ListAsync(
        [FromQuery] ClientListRequest request,
        [FromServices] ClientList.Handler handler,
        CancellationToken cancellationToken
    )
    {
        return await handler.HandleAsync(request, cancellationToken);
    }

    [HttpPut("{id}/ResetSecret")]
    public async Task<ResetClientSecretResponse> ResetSecretAsync(
        [FromRoute] string id,
        ResetClientSecret.Handler handler,
        CancellationToken cancellationToken
    )
    {
        return await handler.HandleAsync(new ResetClientSecretRequest(id), cancellationToken);
    }

    [HttpPut("{id}")]
    public async Task UpdateAsync(
        [FromRoute] string id,
        [FromBody] UpdateClientRequest request,
        [FromServices] UpdateClient.Handler handler,
        CancellationToken cancellationToken
    )
    {
        if (id != request.Id)
        {
            throw ApiException.BadRequest();
        }

        await handler.HandleAsync(request, cancellationToken);
    }
}
