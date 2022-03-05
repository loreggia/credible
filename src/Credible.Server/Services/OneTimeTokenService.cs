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

    public OneTimeTokenService(
        IClaimsPrincipalAccessor claimsPrincipalAccessor,
        ApplicationDbContext dbContext)
    {
        _claimsPrincipalAccessor = claimsPrincipalAccessor;
        _dbContext = dbContext;
    }

    public async Task<Guid> CreateTokenAsync(DateTimeOffset expiresAt, params string[] scopes)
    {
        var userUid = _claimsPrincipalAccessor.ClaimsPrincipal.GetUid()
                      ?? throw ApiException.Unauthorized();

        var entity = new OneTimeTokenEntity
        {
            UserUid = userUid,
            Token = Guid.NewGuid(),
            ExpiresAt = expiresAt,
            Scopes = string.Join(",", scopes)
        };
        await _dbContext.OneTimeTokens.AddAsync(entity);
        await _dbContext.SaveChangesAsync();

        return entity.Token;
    }

    public async Task<OneTimeToken?> ValidateTokenAsync(Guid token)
    {
        var tokenEntity = await _dbContext.OneTimeTokens.FirstOrDefaultAsync(t => t.Token == token);

        if (tokenEntity == null || tokenEntity.ExpiresAt < DateTimeOffset.Now)
        {
            return null;
        }

        var userEntity = await _dbContext.Users.FindByUidAsync(tokenEntity.UserUid);

        if (userEntity == null)
        {
            return null;
        }

        return new OneTimeToken(userEntity.Uid, tokenEntity.Scopes?.Split(','));
    }
}
