using Credible.Server.DataAccess;
using Credible.Server.Features.Clients;
using Credible.Server.Infrastructure;
using Credible.Shared.Models.Home;
using Microsoft.EntityFrameworkCore;
using OpenIddict.EntityFrameworkCore.Models;

namespace Credible.Server.Features.Home;

/// <summary>
/// Checks whether the server has a secret and a client. It's about the server, not what the caller may read, so it
/// tells only whether there's any.
/// </summary>
public static class HomeSetupQuery
{
    public sealed class Handler : IRequestHandler<HomeSetup>
    {
        private readonly ApplicationDbContext _dbContext;

        public Handler(ApplicationDbContext dbContext)
        {
            _dbContext = dbContext;
        }

        public async Task<HomeSetup> HandleAsync(CancellationToken cancellationToken = default)
        {
            var hasSecrets = await _dbContext.Secrets.AnyAsync(cancellationToken);
            var hasClients = await _dbContext
                .Set<OpenIddictEntityFrameworkCoreApplication>()
                .Where(ClientKeys.IsManaged)
                .AnyAsync(cancellationToken);
            return new HomeSetup(hasSecrets, hasClients);
        }
    }
}
