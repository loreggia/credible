using Credible.Shared.Models.Clients;
using MediatR;
using OpenIddict.Abstractions;

namespace Credible.Server.Features.Clients;

public static class List
{
    public sealed class Handler : IRequestHandler<ListRequest, ListResponse>
    {
        private readonly IOpenIddictApplicationManager _applicationManager;
        private readonly ILogger<ClientsController> _logger;

        public Handler(IOpenIddictApplicationManager applicationManager, ILogger<ClientsController> logger)
        {
            _applicationManager = applicationManager;
            _logger = logger;
        }

        public async Task<ListResponse> Handle(ListRequest request, CancellationToken cancellationToken)
        {
            var items = new List<ListResponse.Item>(request.Count ?? 1);
            var count = await _applicationManager.CountAsync(cancellationToken);
            var list = _applicationManager.ListAsync(request.Count, request.Offset, cancellationToken);

            await foreach (var appObject in list.WithCancellation(cancellationToken))
            {
                var id = await _applicationManager.GetIdAsync(appObject, cancellationToken);
                var clientId = await _applicationManager.GetClientIdAsync(appObject, cancellationToken);
                var name = await _applicationManager.GetDisplayNameAsync(appObject, cancellationToken);
                items.Add(new ListResponse.Item(id!, clientId!, name));
            }

            return new ListResponse(count, items);
        }
    }
}