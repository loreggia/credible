using Credible.Server.Features.Shared;
using Credible.Shared.Models;
using MediatR;
using OpenIddict.Abstractions;

namespace Credible.Server.Features.Applications;

public static class List
{
    public sealed class Handler : IRequestHandler<Request, Response>
    {
        private readonly IOpenIddictApplicationManager _applicationManager;
        private readonly ILogger<ApplicationsController> _logger;

        public Handler(IOpenIddictApplicationManager applicationManager, ILogger<ApplicationsController> logger)
        {
            _applicationManager = applicationManager;
            _logger = logger;
        }

        public async Task<Response> Handle(Request request, CancellationToken cancellationToken)
        {
            var applications = new List<Application>(request.Count ?? 1);
            var count = await _applicationManager.CountAsync(cancellationToken);
            var list = _applicationManager.ListAsync(request.Count, request.Offset, cancellationToken);

            await foreach (var appObject in list.WithCancellation(cancellationToken))
            {
                var application = await _applicationManager.GetModelAsync(appObject, cancellationToken);

                if (application != null)
                {
                    applications.Add(application);
                }
            }

            return new Response(count, applications.Select(a => new Response.ResponseItem(a.Id, a.ClientId, a.Name)));
        }
    }

    public sealed record Request(int? Count = null, int? Offset = null) : IRequest<Response>;

    public sealed record Response(long TotalCount, IEnumerable<Response.ResponseItem> Items)
    {
        public sealed record ResponseItem(string Id, string ClientId, string? Name);
    }
}