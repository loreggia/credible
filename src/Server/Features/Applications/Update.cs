using Credible.Server.Infrastructure;
using MediatR;
using OpenIddict.Abstractions;

namespace Credible.Server.Features.Applications;

public static class Update
{
    public sealed class Handler : IRequestHandler<Request>
    {
        private readonly IOpenIddictApplicationManager _applicationManager;

        public Handler(IOpenIddictApplicationManager applicationManager)
        {
            _applicationManager = applicationManager;
        }

        public async Task<Unit> Handle(Request request, CancellationToken cancellationToken)
        {
            var application = await _applicationManager.FindByIdAsync(request.Id, cancellationToken);

            if (application == null)
            {
                throw ApiException.NotFound();
            }

            var descriptor = new OpenIddictApplicationDescriptor();
            await _applicationManager.PopulateAsync(descriptor, application, cancellationToken);
            descriptor.DisplayName = request.Name;
            await _applicationManager.UpdateAsync(application, descriptor, cancellationToken);

            return Unit.Value;
        }
    }

    public sealed record Request(string Id, string Name) : IRequest;
}