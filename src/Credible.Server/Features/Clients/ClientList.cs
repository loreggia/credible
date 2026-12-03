using Credible.Server.DataAccess;
using Credible.Server.Infrastructure;
using Credible.Server.Services;
using Credible.Shared;
using Credible.Shared.Models;
using Credible.Shared.Models.Clients;
using Credible.Shared.Models.Permissions;
using FluentValidation;
using OpenIddict.Abstractions;
using OpenIddict.Core;
using OpenIddict.EntityFrameworkCore.Models;

namespace Credible.Server.Features.Clients;

public static class ClientList
{
    public sealed class Handler : IRequestHandler<ClientListRequest, ListResponse<ClientListItem>>
    {
        private readonly IPermissionService _permissionService;
        private readonly IOpenIddictApplicationManager _applicationManager;
        private readonly RequestValidator _validator;

        public Handler(
            IPermissionService permissionService,
            OpenIddictApplicationManager<OpenIddictEntityFrameworkCoreApplication> applicationManager,
            RequestValidator validator
        )
        {
            _permissionService = permissionService;
            _applicationManager = applicationManager;
            _validator = validator;
        }

        public async Task<ListResponse<ClientListItem>> HandleAsync(
            ClientListRequest request,
            CancellationToken cancellationToken = default
        )
        {
            await _permissionService.RequireAreaPermissionAsync(
                PermissionArea.Clients,
                PermissionLevel.Read,
                cancellationToken
            );

            await _validator.ValidateAndThrowAsync(request, cancellationToken);

            IQueryable<OpenIddictEntityFrameworkCoreApplication> Filter(IQueryable<object> source)
            {
                // the UI's own client isn't managed here; leave it out of the query so the count and pages match
                return source
                    .Cast<OpenIddictEntityFrameworkCoreApplication>()
                    .Where(app => app.ClientId != SharedGlobals.UiClientId)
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
                var keys = await ClientKeys.GetKeysAsync(_applicationManager, app, cancellationToken);
                items.Add(new ClientListItem(app.ClientId!, app.DisplayName!, keys));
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
