using Credible.Server.Infrastructure;
using Credible.Shared.Models.Clients;
using FluentValidation;
using OpenIddict.Abstractions;

namespace Credible.Server.Features.Clients;

public static class DeleteClient
{
    public sealed class Handler : ICommandHandler<DeleteClientRequest>
    {
        private readonly IOpenIddictApplicationManager _applicationManager;
        private readonly RequestValidator _validator;

        public Handler(IOpenIddictApplicationManager applicationManager, RequestValidator validator)
        {
            _applicationManager = applicationManager;
            _validator = validator;
        }

        public async Task HandleAsync(DeleteClientRequest request, CancellationToken cancellationToken = default)
        {
            await _validator.ValidateAndThrowAsync(request, cancellationToken);

            var app = await _applicationManager.FindByClientIdAsync(request.Id, cancellationToken)
                      ?? throw ApiException.NotFound();

            await _applicationManager.DeleteAsync(app, cancellationToken);
        }
    }

    public sealed class RequestValidator : AbstractValidator<DeleteClientRequest>
    {
        public RequestValidator()
        {
            RuleFor(x => x.Id).NotEmpty();
        }
    }
}
