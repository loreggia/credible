using Credible.Server.Infrastructure;
using Credible.Shared.Models.Clients;
using FluentValidation;
using OpenIddict.Abstractions;

namespace Credible.Server.Features.Clients;

public static class UpdateClient
{
    public sealed class Handler : ICommandHandler<UpdateClientRequest>
    {
        private readonly IOpenIddictApplicationManager _applicationManager;
        private readonly RequestValidator _validator;

        public Handler(IOpenIddictApplicationManager applicationManager, RequestValidator validator)
        {
            _applicationManager = applicationManager;
            _validator = validator;
        }

        public async Task HandleAsync(UpdateClientRequest request, CancellationToken cancellationToken = default)
        {
            await _validator.ValidateAndThrowAsync(request, cancellationToken);

            var application = await _applicationManager.FindByClientIdAsync(request.Id, cancellationToken);

            if (application == null)
            {
                throw ApiException.NotFound();
            }

            var descriptor = new OpenIddictApplicationDescriptor();
            await _applicationManager.PopulateAsync(descriptor, application, cancellationToken);
            descriptor.DisplayName = request.Name;
            await _applicationManager.UpdateAsync(application, descriptor, cancellationToken);
        }
    }

    public sealed class RequestValidator : AbstractValidator<UpdateClientRequest>
    {
        public RequestValidator()
        {
            RuleFor(x => x.Id).NotEmpty();
            RuleFor(x => x.Name).NotEmpty();
        }
    }
}
