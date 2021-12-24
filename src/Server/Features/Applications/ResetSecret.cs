using Credible.Server.Infrastructure;
using MediatR;
using OpenIddict.Abstractions;

namespace Credible.Server.Features.Applications;

public static class ResetSecret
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
            var application = await _applicationManager.FindByIdAsync(request.Id, cancellationToken);

            if (application == null)
            {
                throw ApiException.NotFound();
            }

            var secret = Guid.NewGuid().ToString("D");
            await _applicationManager.UpdateAsync(application, secret, cancellationToken);

            return new Response(secret);
        }
    }

    public sealed record Request(string Id) : IRequest<Response>;

    public sealed record Response(string ClientSecret);
}