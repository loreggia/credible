using System.Security.Claims;
using Credible.Server.Authentication;
using Microsoft.Extensions.DependencyInjection;

namespace Credible.Server.Tests;

public static class Extensions
{
    public static IServiceCollection AddTestClaimsPrincipalAccessor(this IServiceCollection services)
    {
        return services.AddScoped<IClaimsPrincipalAccessor, TestClaimsPrincipalAccessor>();
    }

    private sealed class TestClaimsPrincipalAccessor : IClaimsPrincipalAccessor
    {
        public ClaimsPrincipal ClaimsPrincipal => new ClaimsPrincipal(new ClaimsIdentity());
    }
}
