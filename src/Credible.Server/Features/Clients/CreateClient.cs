using Credible.Shared;
using Credible.Shared.Models.Clients;
using FluentValidation;
using MediatR;
using OpenIddict.Abstractions;
using static OpenIddict.Abstractions.OpenIddictConstants;

namespace Credible.Server.Features.Clients;

public static class CreateClient
{
    public sealed class Handler : IRequestHandler<CreateClientRequest, CreateClientResponse>
    {
        private readonly IOpenIddictApplicationManager _applicationManager;

        public Handler(IOpenIddictApplicationManager applicationManager)
        {
            _applicationManager = applicationManager;
        }

        public async Task<CreateClientResponse> Handle(CreateClientRequest request, CancellationToken cancellationToken)
        {
            var desc = new OpenIddictApplicationDescriptor
            {
                ClientId = Guid.NewGuid().ToString("D"),
                ClientSecret = RandomStringGenerator.GetString(32),
                DisplayName = request.Name,
                Type = ClientTypes.Confidential,
                Permissions =
                {
                    OpenIddictConstants.Permissions.Endpoints.Token,
                    OpenIddictConstants.Permissions.GrantTypes.ClientCredentials,
                    OpenIddictConstants.Permissions.Prefixes.Scope + Shared.SharedGlobals.Scopes.Api
                }
            };
            var appObject = await _applicationManager.CreateAsync(desc, cancellationToken);
            var name = await _applicationManager.GetDisplayNameAsync(appObject, cancellationToken);
            return new CreateClientResponse(name!, desc.ClientId, desc.ClientSecret);
        }
    }

    public sealed class Validator : AbstractValidator<CreateClientRequest>
    {
        public Validator()
        {
            RuleFor(x => x.Name).NotEmpty();
        }
    }
}
