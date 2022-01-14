using Credible.Server.Infrastructure;
using Credible.Shared.Models.Clients;
using MediatR;
using OpenIddict.Abstractions;

namespace Credible.Server.Features.Clients;

public static class Delete
{
    public sealed class Handler : IRequestHandler<ClientDeleteRequest>
    {
        private readonly IOpenIddictApplicationManager _applicationManager;

        public Handler(IOpenIddictApplicationManager applicationManager)
        {
            _applicationManager = applicationManager;
        }

        public async Task<Unit> Handle(ClientDeleteRequest request, CancellationToken cancellationToken)
        {
            var app = await _applicationManager.FindByIdAsync(request.Id, cancellationToken)
                ?? throw ApiException.NotFound();

            await _applicationManager.DeleteAsync(app, cancellationToken);

            return Unit.Value;
        }
    }
}
