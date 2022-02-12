using Credible.Shared;
using Credible.Shared.Models;
using Credible.Shared.Models.Clients;
using MediatR;
using OpenIddict.Abstractions;

namespace Credible.Server.Features.Clients;

public static class ClientList
{
    public sealed class Handler : IRequestHandler<ListRequest<ClientListItem>, ListResponse<ClientListItem>>
    {
        private readonly IOpenIddictApplicationManager _applicationManager;

        public Handler(IOpenIddictApplicationManager applicationManager)
        {
            _applicationManager = applicationManager;
        }

        public async Task<ListResponse<ClientListItem>> Handle(ListRequest<ClientListItem> request, CancellationToken cancellationToken)
        {
            var items = new List<ClientListItem>(request.PageSize ?? 1);
            var count = await _applicationManager.CountAsync(cancellationToken);
            var list = _applicationManager.ListAsync(request.PageSize, request.PageIndex * request.PageSize, cancellationToken);

            await foreach (var appObject in list.WithCancellation(cancellationToken))
            {
                var clientId = await _applicationManager.GetClientIdAsync(appObject, cancellationToken);
                if (clientId == SharedGlobals.UiClientId)
                {
                    continue;
                }
                var id = await _applicationManager.GetIdAsync(appObject, cancellationToken);
                var name = await _applicationManager.GetDisplayNameAsync(appObject, cancellationToken);
                items.Add(new ClientListItem(id!, clientId!, name!));
            }

            return new ListResponse<ClientListItem>(count, items);
        }
    }
}
