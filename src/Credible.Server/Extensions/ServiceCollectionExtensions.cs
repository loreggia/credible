using System.Reflection;
using Credible.Server.Authentication;
using Credible.Server.Authorization;
using Credible.Server.DataAccess;
using Credible.Server.DataAccess.Entities;
using Credible.Server.DataAccess.ProviderContexts;
using Credible.Server.Infrastructure.Email;
using Credible.Server.Jobs;
using Credible.Server.Services;
using Credible.Shared;
using Credible.Shared.Extensions;
using FluentValidation;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Identity.UI.Services;
using Microsoft.AspNetCore.Mvc.Infrastructure;
using Microsoft.AspNetCore.Mvc.Routing;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;
using OpenIddict.Abstractions;
using Quartz;
using static OpenIddict.Abstractions.OpenIddictConstants;

namespace Credible.Server.Extensions;

public static class ServiceCollectionExtensions
{
    public static IServiceCollection AddCredibleDatabase(this IServiceCollection services, IConfiguration configuration)
    {
        services.AddOptions<DbOptions>()
            .BindConfiguration(DbOptions.Section)
            .ValidateDataAnnotations()
            .ValidateOnStart();

        var dbOptions = configuration
            .GetRequiredSection(DbOptions.Section)
            .Get<DbOptions>()
            ?? throw new OptionsValidationException(DbOptions.Section, typeof(DbOptions), new[] { "Missing section." });

        services.AddScoped<AuditInterceptor>();
        services.AddScoped<EntityInterceptor>();

        void ConfigureOptions(IServiceProvider serviceProvider, DbContextOptionsBuilder options)
        {
            options.AddInterceptors(
                serviceProvider.GetRequiredService<AuditInterceptor>(),
                serviceProvider.GetRequiredService<EntityInterceptor>()
            );
        }

        switch (dbOptions.Provider)
        {
            case DbProviderType.Sqlite:
                services.AddDbContext<ApplicationDbContext, SqliteDbContext>(ConfigureOptions);
                break;

            case DbProviderType.SqlServer:
                services.AddDbContext<ApplicationDbContext, SqlServerDbContext>(ConfigureOptions);
                break;

            case DbProviderType.PostgreSql:
                services.AddDbContext<ApplicationDbContext, PostgreSqlDbContext>(ConfigureOptions);
                break;

            default:
                throw new ArgumentOutOfRangeException(nameof(dbOptions.Provider), "Invalid db provider.");
        }

        return services;
    }

    public static IServiceCollection AddCredibleIdentity(this IServiceCollection services, IConfiguration configuration)
    {
        // register email services
        services.AddOptions<EmailOptions>()
            .BindConfiguration(EmailOptions.Section)
            .ValidateDataAnnotations()
            .ValidateOnStart();

        var emailOptions = configuration
            .GetRequiredSection(EmailOptions.Section)
            .Get<EmailOptions>()
            ?? throw new OptionsValidationException(EmailOptions.Section, typeof(EmailOptions), new[] { "Missing section." });

        switch (emailOptions.Provider)
        {
            case EmailProviderType.Smtp:
                services.AddTransient<IEmailSender, SmtpEmailSender>();
                break;

            case EmailProviderType.SendGrid:
                services.AddTransient<IEmailSender, SendGridEmailSender>();
                break;

            default:
                throw new ArgumentOutOfRangeException(nameof(emailOptions.Provider), "Invalid email provider.");
        }

        services.AddSingleton<IActionContextAccessor, ActionContextAccessor>();
        services.AddScoped<IUrlHelper>(sp =>
        {
            var actionContext = sp.GetRequiredService<IActionContextAccessor>().ActionContext;
            return sp.GetRequiredService<IUrlHelperFactory>().GetUrlHelper(actionContext!);
        });
        services.AddScoped<IIdentityEmailService, IdentityEmailService>();

        // add asp.net identity
        services.AddDefaultIdentity<UserEntity>(options => options.ConfigureDefaults())
            .AddRoles<RoleEntity>()
            .AddEntityFrameworkStores<ApplicationDbContext>();

        // add Quartz
        services.AddQuartz(options =>
        {
            options.UseMicrosoftDependencyInjectionJobFactory();
            options.UseSimpleTypeLoader();
            options.UseInMemoryStore();

            options.AddJob<OneTimeTokenCleanupJob>(OneTimeTokenCleanupJob.Key)
                .AddTrigger(t =>
                {
                    t.ForJob(OneTimeTokenCleanupJob.Key)
                        .WithSimpleSchedule(s => s.WithIntervalInMinutes(5).RepeatForever())
                        .StartNow();
                });
        });

        // add OpenIddict
        services.AddOpenIddict()
            .AddCore(options =>
            {
                options.UseEntityFrameworkCore()
                    .UseDbContext<ApplicationDbContext>();

                // Enable Quartz.NET integration.
                options.UseQuartz();
            })
            .AddServer(options =>
            {
                options.SetAuthorizationEndpointUris("/connect/authorize")
                    .SetLogoutEndpointUris("/connect/logout")
                    .SetTokenEndpointUris("/connect/token")
                    .SetUserinfoEndpointUris("/connect/userinfo");

                options
                    .AllowClientCredentialsFlow()
                    .AllowAuthorizationCodeFlow()
                    .RequireProofKeyForCodeExchange()
                    .AllowRefreshTokenFlow();

                options
                    .AddDevelopmentEncryptionCertificate()
                    .AddDevelopmentSigningCertificate();
                //options.AddSigningCertificate(signingThumbprint);
                //options.AddEncryptionCertificate(encryptionThumbprint);
                //options.DisableAccessTokenEncryption();

                options.RegisterScopes(Scopes.Email, Scopes.Profile, Scopes.Roles, SharedGlobals.Scopes.Api, SharedGlobals.Scopes.Admin);

                options.UseAspNetCore()
                    .EnableAuthorizationEndpointPassthrough()
                    .EnableLogoutEndpointPassthrough()
                    .EnableStatusCodePagesIntegration()
                    .EnableTokenEndpointPassthrough();
            })
            .AddValidation(options =>
            {
                options.UseLocalServer();
                options.UseAspNetCore();
            });
        services.AddHostedService<RegisterClientStartupService>();

        // add authentication
        services.AddOptions<AuthenticationOptions>()
            .BindConfiguration(AuthenticationOptions.Section)
            .ValidateDataAnnotations()
            .ValidateOnStart();

        var authOptions = configuration
            .GetRequiredSection(AuthenticationOptions.Section)
            .Get<AuthenticationOptions>()
            ?? throw new OptionsValidationException(AuthenticationOptions.Section, typeof(AuthenticationOptions), new[] { "Missing section." });

        // OpenIddictValidationAspNetCoreDefaults.AuthenticationScheme
        var authBuilder = services.AddAuthentication()
            .AddScheme<OneTimeTokenAuthenticationOptions, OneTimeTokenAuthenticationHandler>(OneTimeTokenAuthenticationHandler.DefaultScheme, null);

        if (authOptions.AzureAd.IsEnabled)
        {
            authBuilder.AddOpenIdConnect("AzureAD", "Azure AD",
                options =>
                {
                    options.ClientId = authOptions.AzureAd.ApplicationId;
                    options.Authority = $"{authOptions.AzureAd.Instance.TrimEnd('/')}/{authOptions.AzureAd.TenantId}";
                    options.SignInScheme = IdentityConstants.ExternalScheme;
                    options.UseTokenLifetime = true;
                    options.RequireHttpsMetadata = false;
                });
        }

        // add authorization
        services.AddAuthorization(options =>
        {
            options.AddPolicy(ServerGlobals.Policies.ApiScope, policy =>
            {
                policy.RequireAuthenticatedUser();
                policy.RequireAssertion(context => context.User.HasScope(SharedGlobals.Scopes.Api));
            });
            options.AddPolicy(ServerGlobals.Policies.AdminScope, policy =>
            {
                policy.RequireAuthenticatedUser();
                policy.RequireAssertion(context => context.User.HasScope(SharedGlobals.Scopes.Admin));
            });
            options.AddPolicy(ServerGlobals.Policies.AdminRole, policy =>
            {
                policy.RequireAuthenticatedUser();
                policy.RequireRole(SharedGlobals.Roles.Admin);
            });
        });

        services.AddScoped<IUserClaimsPrincipalFactory<UserEntity>, IdentityUserClaimsPrincipalFactory>();
        services.AddScoped<ClientApplicationPrincipalFactory>();

        services.AddSingleton<IAdminTokenProvider, AdminTokenProvider>();

        services.AddHostedService<LogAdminTokenStartupService>();
        services.AddHostedService<RolesStartupService>();

        return services;
    }

    public static IServiceCollection AddRequestValidation(this IServiceCollection services, params Assembly[] validatorAssemblies)
    {
        services.AddValidatorsFromAssemblies(validatorAssemblies);

        // add shared validators
        var types = validatorAssemblies
            .Append(typeof(SharedGlobals).Assembly)
            .Distinct()
            .SelectMany(a => a.GetTypes())
            .ToList();

        var validatorType = typeof(IValidator<>);
        var abstractValidatorType = typeof(AbstractValidator<>);
        var sharedValidatorTypes = types
            .Where(t => !t.IsGenericType && !t.IsAbstract)
            .Select(t => new
            {
                Type = t,
                BaseType = t.GetBaseType(abstractValidatorType)
            })
            .Where(x => x.BaseType is { GenericTypeArguments.Length: 1 } && x.BaseType.GenericTypeArguments[0] is { IsInterface: true } or { IsAbstract: true })
            .ToList();

        foreach (var sharedValidatorType in sharedValidatorTypes)
        {
            var sharedType = sharedValidatorType.BaseType!.GenericTypeArguments[0];
            foreach (var constraintType in types.Where(t => sharedType.IsAssignableFrom(t) && t.IsClass && !t.IsAbstract && !t.IsGenericType))
            {
                services.AddTransient(validatorType.MakeGenericType(constraintType), sharedValidatorType.Type);
            }
        }

        return services;
    }

    public static void ConfigureDefaults(this IdentityOptions options)
    {
        options.Password.RequiredLength = 8;
        options.Password.RequireDigit = true;
        options.Password.RequireLowercase = true;
        options.Password.RequireUppercase = false;

        options.SignIn.RequireConfirmedAccount = true;

        options.User.RequireUniqueEmail = true;

        options.ClaimsIdentity.UserNameClaimType = Claims.Name;
        options.ClaimsIdentity.UserIdClaimType = Claims.Subject;
        options.ClaimsIdentity.RoleClaimType = Claims.Role;
    }
}
