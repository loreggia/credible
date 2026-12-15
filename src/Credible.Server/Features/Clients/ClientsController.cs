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

    [HttpPost("{id}/Keys")]
    public async Task<ClientKeyResponse> AddKeyAsync(
        [FromRoute] string id,
        [FromBody] AddClientKeyRequest request,
        [FromServices] AddClientKey.Handler handler,
        CancellationToken cancellationToken
    )
    {
        if (id != request.Id)
        {
            throw ApiException.BadRequest();
        }

        return await handler.HandleAsync(request, cancellationToken);
    }

    [HttpDelete("{id}/Keys/{keyId}")]
    public async Task RemoveKeyAsync(
        [FromRoute] string id,
        [FromRoute] string keyId,
        [FromServices] RemoveClientKey.Handler handler,
        CancellationToken cancellationToken
    )
    {
        await handler.HandleAsync(new RemoveClientKeyRequest(id, keyId), cancellationToken);
    }

    [HttpPut("{id}/RegenerateKey")]
    public async Task<ClientKeyResponse> RegenerateKeyAsync(
        [FromRoute] string id,
        [FromServices] RegenerateClientKey.Handler handler,
        CancellationToken cancellationToken
    )
    {
        return await handler.HandleAsync(new RegenerateClientKeyRequest(id), cancellationToken);
    }

    [HttpGet("Federation")]
    public async Task<FederationSettings> GetFederationSettingsAsync(
        [FromServices] GetFederationSettings.Handler handler,
        CancellationToken cancellationToken
    )
    {
        return await handler.HandleAsync(cancellationToken);
    }

    [HttpGet("{id}/FederatedCredentials")]
    public async Task<IReadOnlyList<FederatedCredentialInfo>> ListFederatedCredentialsAsync(
        [FromRoute] string id,
        [FromServices] FederatedCredentialList.Handler handler,
        CancellationToken cancellationToken
    )
    {
        return await handler.HandleAsync(new FederatedCredentialListRequest(id), cancellationToken);
    }

    [HttpPost("{id}/FederatedCredentials")]
    public async Task<FederatedCredentialInfo> AddFederatedCredentialAsync(
        [FromRoute] string id,
        [FromBody] SaveFederatedCredentialRequest request,
        [FromServices] AddFederatedCredential.Handler handler,
        CancellationToken cancellationToken
    )
    {
        if (id != request.ClientId)
        {
            throw ApiException.BadRequest();
        }

        return await handler.HandleAsync(request, cancellationToken);
    }

    [HttpPut("{id}/FederatedCredentials/{uid:guid}")]
    public async Task<FederatedCredentialInfo> UpdateFederatedCredentialAsync(
        [FromRoute] string id,
        [FromRoute] Guid uid,
        [FromBody] SaveFederatedCredentialRequest request,
        [FromServices] UpdateFederatedCredential.Handler handler,
        CancellationToken cancellationToken
    )
    {
        if (id != request.ClientId || uid != request.Uid)
        {
            throw ApiException.BadRequest();
        }

        return await handler.HandleAsync(request, cancellationToken);
    }

    [HttpDelete("{id}/FederatedCredentials/{uid:guid}")]
    public async Task RemoveFederatedCredentialAsync(
        [FromRoute] string id,
        [FromRoute] Guid uid,
        [FromServices] RemoveFederatedCredential.Handler handler,
        CancellationToken cancellationToken
    )
    {
        await handler.HandleAsync(new RemoveFederatedCredentialRequest(id, uid), cancellationToken);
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
