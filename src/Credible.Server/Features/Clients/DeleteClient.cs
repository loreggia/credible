using Credible.Server.Infrastructure;
using Credible.Shared.Models.Clients;
using FluentValidation;
using MediatR;
using OpenIddict.Abstractions;

namespace Credible.Server.Features.Clients;

public static class DeleteClient
{
    public sealed class Handler : IRequestHandler<DeleteClientRequest>
    {
        private readonly IOpenIddictApplicationManager _applicationManager;

        public Handler(IOpenIddictApplicationManager applicationManager)
        {
            _applicationManager = applicationManager;
        }

        public async Task<Unit> Handle(DeleteClientRequest request, CancellationToken cancellationToken)
        {
            var app = await _applicationManager.FindByClientIdAsync(request.Id, cancellationToken)
                ?? throw ApiException.NotFound();

            await _applicationManager.DeleteAsync(app, cancellationToken);

            return Unit.Value;
        }
    }

    public sealed class Validator : AbstractValidator<DeleteClientRequest>
    {
        public Validator()
        {
            RuleFor(x => x.Id).NotEmpty();
        }
    }
}
