using Credible.Server.Authentication;
using Microsoft.Extensions.DependencyInjection;

namespace Credible.Server.Tests;

public static class Extensions
{
    public static IServiceCollection AddTestClaimsPrincipalAccessor(this IServiceCollection services)
    {
        return services.AddScoped<IClaimsPrincipalAccessor, TestClaimsPrincipalAccessor>();
    }
}
