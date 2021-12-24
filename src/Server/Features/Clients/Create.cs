using Credible.Shared.Models.Clients;
using MediatR;
using OpenIddict.Abstractions;
using static OpenIddict.Abstractions.OpenIddictConstants;

namespace Credible.Server.Features.Clients;

public static class Create
{
    public sealed class Handler : IRequestHandler<CreateRequest, CreateResponse>
    {
        private readonly IOpenIddictApplicationManager _applicationManager;

        public Handler(IOpenIddictApplicationManager applicationManager)
        {
            _applicationManager = applicationManager;
        }

        public async Task<CreateResponse> Handle(CreateRequest request, CancellationToken cancellationToken)
        {
            var desc = new OpenIddictApplicationDescriptor
            {
                ClientId = Guid.NewGuid().ToString("D"),
                ClientSecret = Guid.NewGuid().ToString("D"),
                DisplayName = request.Name,
                Type = ClientTypes.Confidential,
                Permissions =
                {
                    Permissions.Endpoints.Token,
                    Permissions.GrantTypes.ClientCredentials,
                    Permissions.Prefixes.Scope + Shared.Globals.Scopes.Api
                }
            };
            var appObject = await _applicationManager.CreateAsync(desc, cancellationToken);
            var name = await _applicationManager.GetDisplayNameAsync(appObject, cancellationToken);
            return new CreateResponse(name!, desc.ClientId, desc.ClientSecret);
        }
    }
}