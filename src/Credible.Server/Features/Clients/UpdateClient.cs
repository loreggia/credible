using Credible.Server.Infrastructure;
using Credible.Shared.Models.Clients;
using FluentValidation;
using MediatR;
using OpenIddict.Abstractions;

namespace Credible.Server.Features.Clients;

public static class UpdateClient
{
    public sealed class Handler : IRequestHandler<UpdateClientRequest>
    {
        private readonly IOpenIddictApplicationManager _applicationManager;

        public Handler(IOpenIddictApplicationManager applicationManager)
        {
            _applicationManager = applicationManager;
        }

        public async Task<Unit> Handle(UpdateClientRequest request, CancellationToken cancellationToken)
        {
            var application = await _applicationManager.FindByClientIdAsync(request.Id, cancellationToken);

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

    public sealed class Validator : AbstractValidator<UpdateClientRequest>
    {
        public Validator()
        {
            RuleFor(x => x.Id).NotEmpty();
            RuleFor(x => x.Name).NotEmpty();
        }
    }
}
