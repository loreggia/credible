using Credible.Server.Infrastructure;
using Credible.Shared;
using Credible.Shared.Models.Clients;
using FluentValidation;
using MediatR;
using OpenIddict.Abstractions;

namespace Credible.Server.Features.Clients;

public static class ResetClientSecret
{
    public sealed class Handler : IRequestHandler<ResetClientSecretRequest, ResetClientSecretResponse>
    {
        private readonly IOpenIddictApplicationManager _applicationManager;

        public Handler(IOpenIddictApplicationManager applicationManager)
        {
            _applicationManager = applicationManager;
        }

        public async Task<ResetClientSecretResponse> Handle(ResetClientSecretRequest request, CancellationToken cancellationToken)
        {
            var application = await _applicationManager.FindByClientIdAsync(request.Id, cancellationToken);

            if (application == null)
            {
                throw ApiException.NotFound();
            }

            var secret = RandomStringGenerator.GetString(32);
            await _applicationManager.UpdateAsync(application, secret, cancellationToken);

            return new ResetClientSecretResponse(secret);
        }
    }

    public sealed class Validator : AbstractValidator<ResetClientSecretRequest>
    {
        public Validator()
        {
            RuleFor(x => x.Id).NotEmpty();
        }
    }
}
