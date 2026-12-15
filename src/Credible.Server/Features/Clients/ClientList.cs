using Credible.Server.DataAccess;
using Credible.Server.Infrastructure;
using Credible.Server.Services;
using Credible.Shared.Models;
using Credible.Shared.Models.Clients;
using Credible.Shared.Models.Permissions;
using FluentValidation;
using Microsoft.EntityFrameworkCore;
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
        private readonly ApplicationDbContext _dbContext;

        public Handler(
            IPermissionService permissionService,
            OpenIddictApplicationManager<OpenIddictEntityFrameworkCoreApplication> applicationManager,
            RequestValidator validator,
            ApplicationDbContext dbContext
        )
        {
            _permissionService = permissionService;
            _applicationManager = applicationManager;
            _validator = validator;
            _dbContext = dbContext;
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
                // the server's own clients aren't managed here; leave them out of the query so the count and pages match
                return source
                    .Cast<OpenIddictEntityFrameworkCoreApplication>()
                    .Where(ClientKeys.IsManaged)
                    .Filtered(request, filter => app => app.DisplayName!.ToLower().Contains(filter));
            }

            var count = await _applicationManager.CountAsync(Filter, cancellationToken);
            var list = _applicationManager.ListAsync(
                source => Filter(source).OrderBy(app => app.DisplayName).Paged(request),
                cancellationToken
            );

            var apps = new List<OpenIddictEntityFrameworkCoreApplication>(request.PageSize ?? 1);
            await foreach (var app in list)
            {
                apps.Add(app);
            }

            var appIds = apps.Select(a => a.Id!).ToList();
            var federatedCounts = await _dbContext
                .FederatedCredentials.Where(c => appIds.Contains(c.ApplicationId))
                .GroupBy(c => c.ApplicationId)
                .Select(g => new { ApplicationId = g.Key, Count = g.Count() })
                .ToDictionaryAsync(g => g.ApplicationId, g => g.Count, cancellationToken);

            var items = new List<ClientListItem>(apps.Count);
            foreach (var app in apps)
            {
                var keys = await ClientKeys.GetKeysAsync(_applicationManager, app, cancellationToken);
                items.Add(
                    new ClientListItem(
                        app.ClientId!,
                        app.DisplayName!,
                        keys,
                        federatedCounts.GetValueOrDefault(app.Id!)
                    )
                );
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
