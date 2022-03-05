using Credible.Server.Models;

namespace Credible.Server.Services;

public interface IOneTimeTokenService
{
    Task<Guid> CreateTokenAsync(DateTimeOffset expiresAt, params string[] scopes);

    Task<OneTimeToken?> ValidateTokenAsync(Guid token);
}
