using Credible.Server.Authentication;
using Credible.Shared;
using Credible.Shared.Models;
using Credible.Shared.Models.Clients;
using MediatR;
using Microsoft.Extensions.Options;
using OpenIddict.Abstractions;

namespace Credible.Server.Features.Clients;

public static class List
{
    public sealed class Handler : IRequestHandler<ListRequest<ListItem>, ListResponse<ListItem>>
    {
        private readonly IOpenIddictApplicationManager _applicationManager;
        private readonly IOptions<AuthenticationOptions> _authenticationOptions;

        public Handler(IOpenIddictApplicationManager applicationManager, IOptions<AuthenticationOptions> authenticationOptions)
        {
            _applicationManager = applicationManager;
            _authenticationOptions = authenticationOptions;
        }

        public async Task<ListResponse<ListItem>> Handle(ListRequest<ListItem> request, CancellationToken cancellationToken)
        {
            var items = new List<ListItem>(request.Count ?? 1);
            var count = await _applicationManager.CountAsync(cancellationToken);
            var list = _applicationManager.ListAsync(request.Count, request.Offset, cancellationToken);

            await foreach (var appObject in list.WithCancellation(cancellationToken))
            {
                var clientId = await _applicationManager.GetClientIdAsync(appObject, cancellationToken);
                if (clientId == Globals.UiClientId)
                {
                    continue;
                }
                var id = await _applicationManager.GetIdAsync(appObject, cancellationToken);
                var name = await _applicationManager.GetDisplayNameAsync(appObject, cancellationToken);
                items.Add(new ListItem(id!, clientId!, name!));
            }

            return new ListResponse<ListItem>(count, items);
        }
    }
}
