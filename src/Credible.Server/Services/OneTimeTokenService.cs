using Credible.Server.Authentication;
using Credible.Server.Authorization;
using Credible.Server.DataAccess;
using Credible.Server.DataAccess.Entities;
using Credible.Server.Infrastructure;
using Credible.Server.Models;
using Microsoft.EntityFrameworkCore;

namespace Credible.Server.Services;

public class OneTimeTokenService : IOneTimeTokenService
{
    private readonly IClaimsPrincipalAccessor _claimsPrincipalAccessor;
    private readonly ApplicationDbContext _dbContext;

    public OneTimeTokenService(IClaimsPrincipalAccessor claimsPrincipalAccessor, ApplicationDbContext dbContext)
    {
        _claimsPrincipalAccessor = claimsPrincipalAccessor;
        _dbContext = dbContext;
    }

    public async Task<Guid> CreateTokenAsync(DateTimeOffset expiresAt, params string[] scopes)
    {
        var principal = _claimsPrincipalAccessor.ClaimsPrincipal;
        var identityUid = principal.GetUid() ?? throw ApiException.Unauthorized();
        var identityType = principal.GetIdentityType() ?? throw ApiException.Unauthorized();

        var entity = new OneTimeTokenEntity
        {
            IdentityUid = identityUid,
            IdentityType = identityType,
            Token = Guid.NewGuid(),
            ExpiresAt = expiresAt,
            Scopes = string.Join(",", scopes),
        };
        await _dbContext.OneTimeTokens.AddAsync(entity);
        await _dbContext.SaveChangesAsync();

        return entity.Token;
    }

    public async Task<OneTimeToken?> ValidateAndDeleteTokenAsync(Guid token)
    {
        var tokenEntity = await _dbContext.OneTimeTokens.FirstOrDefaultAsync(t => t.Token == token);

        if (tokenEntity == null || tokenEntity.ExpiresAt < DateTimeOffset.Now)
        {
            return null;
        }

        var result = new OneTimeToken(
            tokenEntity.IdentityUid,
            tokenEntity.IdentityType,
            tokenEntity.Scopes?.Split(',')
        );

        _dbContext.OneTimeTokens.Remove(tokenEntity);
        await _dbContext.SaveChangesAsync();

        return result;
    }
}
