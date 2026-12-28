using Credible.Server.Authentication;
using Credible.Server.DataAccess;
using Credible.Server.DataAccess.Entities;
using Credible.Server.Extensions;
using Credible.Server.Services;
using Microsoft.AspNetCore.Identity;

namespace Credible.Server.Tests;

public static class Extensions
{
    public static IServiceCollection AddTestIdentity(this IServiceCollection services)
    {
        services.AddScoped<IIdentityEmailService, IdentityEmailService>();

        services
            .AddIdentity<UserEntity, RoleEntity>(options => options.ConfigureDefaults())
            .AddErrorDescriber<LocalizedIdentityErrorDescriber>()
            .AddEntityFrameworkStores<ApplicationDbContext>()
            .AddDefaultTokenProviders();

        services.AddOpenIddict(options =>
            options.AddCore().UseEntityFrameworkCore().UseDbContext<ApplicationDbContext>()
        );

        return services;
    }
}
