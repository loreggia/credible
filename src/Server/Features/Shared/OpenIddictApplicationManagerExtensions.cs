using Credible.Shared.Models;
using OpenIddict.Abstractions;

namespace Credible.Server.Features.Shared;

public static class OpenIddictApplicationManagerExtensions
{
    public static async Task<Application?> GetModelAsync(this IOpenIddictApplicationManager applicationManager, object app, CancellationToken cancellationToken = default)
    {
        var id = await applicationManager.GetIdAsync(app, cancellationToken);
        var clientId = await applicationManager.GetClientIdAsync(app, cancellationToken);

        if (id == null || clientId == null)
        {
            return null;
        }

        var name = await applicationManager.GetDisplayNameAsync(app, cancellationToken);

        return new Application(id, clientId, name);
    }
}