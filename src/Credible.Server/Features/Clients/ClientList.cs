using Credible.Server.DataAccess;
using Credible.Server.Infrastructure;
using Credible.Shared;
using Credible.Shared.Models;
using Credible.Shared.Models.Clients;
using FluentValidation;
using OpenIddict.Abstractions;
using OpenIddict.Core;
using OpenIddict.EntityFrameworkCore.Models;

namespace Credible.Server.Features.Clients;

public static class ClientList
{
    public sealed class Handler : IRequestHandler<ClientListRequest, ListResponse<ClientListItem>>
    {
        private readonly IOpenIddictApplicationManager _applicationManager;
        private readonly RequestValidator _validator;

        public Handler(
            OpenIddictApplicationManager<OpenIddictEntityFrameworkCoreApplication> applicationManager,
            RequestValidator validator
        )
        {
            _applicationManager = applicationManager;
            _validator = validator;
        }

        public async Task<ListResponse<ClientListItem>> HandleAsync(
            ClientListRequest request,
            CancellationToken cancellationToken = default
        )
        {
            await _validator.ValidateAndThrowAsync(request, cancellationToken);

            IQueryable<OpenIddictEntityFrameworkCoreApplication> Filter(IQueryable<object> source)
            {
                return source
                    .Cast<OpenIddictEntityFrameworkCoreApplication>()
                    .Filtered(request, filter => app => app.DisplayName!.ToLower().Contains(filter));
            }

            var count = await _applicationManager.CountAsync(Filter, cancellationToken);
            var list = _applicationManager.ListAsync(
                source => Filter(source).OrderBy(app => app.DisplayName).Paged(request),
                cancellationToken
            );

            var items = new List<ClientListItem>(request.PageSize ?? 1);

            await foreach (var app in list)
            {
                var clientId = app.ClientId;
                if (clientId == SharedGlobals.UiClientId)
                {
                    continue;
                }
                items.Add(new ClientListItem(clientId!, app.DisplayName!));
            }

            return new ListResponse<ClientListItem>(count, items);
        }
    }

    public sealed class RequestValidator : AbstractValidator<ClientListRequest>
    {
        public RequestValidator()
        {
            Include(new ListRequestValidator());
        }
    }
}
