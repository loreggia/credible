using Credible.Server.DataAccess.Entities;
using Credible.Server.Jobs;
using Credible.Server.Services;
using Credible.Shared.Models.Authentication;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using TUnit.Assertions.Enums;

namespace Credible.Server.Tests.Services;

public class OneTimeTokenServiceTest : DbContextTest
{
    private IOneTimeTokenService Service => ServiceProvider.GetRequiredService<IOneTimeTokenService>();

    protected override void ConfigureServices(IServiceCollection services, IConfigurationRoot config)
    {
        base.ConfigureServices(services, config);
        services.AddScoped<IOneTimeTokenService, OneTimeTokenService>();
        services.AddScoped<OneTimeTokenCleanupJob>();
    }

    [Test]
    public async Task Token_IsValidOnce_ForTheCreatingIdentity()
    {
        var userUid = (
            (TestClaimsPrincipalAccessor)
                ServiceProvider.GetRequiredService<Server.Authentication.IClaimsPrincipalAccessor>()
        ).UserUid;

        var token = await Service.CreateTokenAsync(DateTimeOffset.Now.AddMinutes(1), "file", "download");

        var result = await Service.ValidateAndDeleteTokenAsync(token);
        await Assert.That(result).IsNotNull();
        await Assert.That(result!.IdentityUid).IsEqualTo(userUid);
        await Assert.That(result.IdentityType).IsEqualTo(IdentityType.User);
        await Assert.That(result.Scopes).IsEquivalentTo(["file", "download"], CollectionOrdering.Matching);

        await Assert.That(await Service.ValidateAndDeleteTokenAsync(token)).IsNull();
    }

    [Test]
    public async Task ExpiredToken_IsInvalid()
    {
        var token = await Service.CreateTokenAsync(DateTimeOffset.Now.AddSeconds(-1));

        await Assert.That(await Service.ValidateAndDeleteTokenAsync(token)).IsNull();
    }

    [Test]
    public async Task UnknownToken_IsInvalid()
    {
        await Assert.That(await Service.ValidateAndDeleteTokenAsync(Guid.NewGuid())).IsNull();
    }

    [Test]
    public async Task CleanupJob_DeletesOnlyExpiredTokens()
    {
        var valid = await Service.CreateTokenAsync(DateTimeOffset.Now.AddMinutes(1));
        await Service.CreateTokenAsync(DateTimeOffset.Now.AddMinutes(-1));
        await Service.CreateTokenAsync(DateTimeOffset.Now.AddHours(-1));

        var job = ServiceProvider.GetRequiredService<OneTimeTokenCleanupJob>();
        await job.Execute(null!, CancellationToken.None);

        var tokens = await DbContext.Set<OneTimeTokenEntity>().AsNoTracking().Select(t => t.Token).ToListAsync();
        await Assert.That(tokens).IsEquivalentTo([valid]);
    }
}
