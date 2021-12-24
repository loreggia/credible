using MediatR;
using OpenIddict.Abstractions;
using static OpenIddict.Abstractions.OpenIddictConstants;

namespace Credible.Server.Features.Applications;

public static class Create
{
    public sealed class Handler : IRequestHandler<Request, Response>
    {
        private readonly IOpenIddictApplicationManager _applicationManager;

        public Handler(IOpenIddictApplicationManager applicationManager)
        {
            _applicationManager = applicationManager;
        }

        public async Task<Response> Handle(Request request, CancellationToken cancellationToken)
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
                    Permissions.Prefixes.Scope + Globals.Scopes.Api
                }
            };
            var appObject = await _applicationManager.CreateAsync(desc, cancellationToken);
            var name = await _applicationManager.GetDisplayNameAsync(appObject, cancellationToken);
            return new Response(name!, desc.ClientId, desc.ClientSecret);
        }
    }

    public sealed record Request(string Name) : IRequest<Response>;

    public sealed record Response(string Name, string ClientId, string ClientSecret);
}