using Credible.Server.Infrastructure;
using Credible.Shared.Models.Clients;
using MediatR;
using OpenIddict.Abstractions;

namespace Credible.Server.Features.Clients;

public static class ResetSecret
{
    public sealed class Handler : IRequestHandler<ResetSecretRequest, ResetSecretResponse>
    {
        private readonly IOpenIddictApplicationManager _applicationManager;

        public Handler(IOpenIddictApplicationManager applicationManager)
        {
            _applicationManager = applicationManager;
        }

        public async Task<ResetSecretResponse> Handle(ResetSecretRequest request, CancellationToken cancellationToken)
        {
            var application = await _applicationManager.FindByIdAsync(request.Id, cancellationToken);

            if (application == null)
            {
                throw ApiException.NotFound();
            }

            var secret = Guid.NewGuid().ToString("D");
            await _applicationManager.UpdateAsync(application, secret, cancellationToken);

            return new ResetSecretResponse(secret);
        }
    }
}