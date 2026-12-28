using System.Reflection;
using Credible.Server.Authentication;
using Credible.Server.Authentication.Federation;
using Credible.Server.Authentication.TokenCertificates;
using Credible.Server.Authorization;
using Credible.Server.DataAccess;
using Credible.Server.DataAccess.Entities;
using Credible.Server.DataAccess.ProviderContexts;
using Credible.Server.Infrastructure;
using Credible.Server.Infrastructure.Email;
using Credible.Server.Jobs;
using Credible.Server.Services;
using Credible.Shared;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.Options;
using OpenIddict.Abstractions;
using OpenIddict.Server;
using OpenIddict.Validation;
using Quartz;
using static OpenIddict.Abstractions.OpenIddictConstants;

namespace Credible.Server.Extensions;

public static class ServiceCollectionExtensions
{
    public static IServiceCollection AddCredibleDatabase(this IServiceCollection services, IConfiguration configuration)
    {
        services
            .AddOptions<DbOptions>()
            .BindConfiguration(DbOptions.Section)
            .ValidateDataAnnotations()
            .ValidateOnStart();

        var dbOptions = configuration.GetRequiredSection(DbOptions.Section).Get<DbOptions>()
            ?? throw new OptionsValidationException(DbOptions.Section, typeof(DbOptions), ["Missing section."]);

        services.AddScoped<AuditInterceptor>();
        services.AddScoped<EntityInterceptor>();

        void ConfigureOptions(IServiceProvider serviceProvider, DbContextOptionsBuilder options)
        {
            options.AddInterceptors(
                serviceProvider.GetRequiredService<EntityInterceptor>(),
                serviceProvider.GetRequiredService<AuditInterceptor>()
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
        services
            .AddOptions<EmailOptions>()
            .BindConfiguration(EmailOptions.Section)
            .ValidateDataAnnotations()
            .ValidateOnStart();

        services.AddSingleton<IPostConfigureOptions<EmailOptions>, EmailOptionsDefaults>();
        services.AddSingleton<IValidateOptions<EmailOptions>, EmailOptionsValidator>();

        // the provider can change at runtime, so the sender is picked for each mail
        services.AddTransient<SmtpEmailProvider>();
        services.AddTransient<SendGridEmailProvider>();
        services.AddTransient<IEmailSender, EmailSender>();
        services.AddSingleton<EmailRenderer>();

        services.AddScoped<IIdentityEmailService, IdentityEmailService>();

        // add asp.net identity
        services
            .AddDefaultIdentity<UserEntity>(options => options.ConfigureDefaults())
            .AddRoles<RoleEntity>()
            .AddErrorDescriber<LocalizedIdentityErrorDescriber>()
            .AddEntityFrameworkStores<ApplicationDbContext>();

        // add Quartz
        services.AddQuartz(options =>
        {
            options.UseSimpleTypeLoader();
            options.UseInMemoryStore();

            options
                .AddJob<SecretVersionCleanupJob>(j => j.WithIdentity(SecretVersionCleanupJob.Key))
                .AddTrigger(t =>
                {
                    t.ForJob(SecretVersionCleanupJob.Key)
                        .WithSimpleSchedule(s => s.WithInterval(SecretVersionCleanupJob.Interval).RepeatForever())
                        .StartNow();
                });

            options
                .AddJob<SecretExpiryNotificationJob>(j => j.WithIdentity(SecretExpiryNotificationJob.Key))
                .AddTrigger(t =>
                {
                    t.ForJob(SecretExpiryNotificationJob.Key)
                        .WithSimpleSchedule(s => s.WithInterval(SecretExpiryNotificationJob.Interval).RepeatForever())
                        .StartAt(DateTimeOffset.UtcNow.AddMinutes(1));
                });

            // the settings are loaded on startup (Program); this picks up changes made by other instances
            options
                .AddJob<RuntimeSettingsRefreshJob>(j => j.WithIdentity(RuntimeSettingsRefreshJob.Key))
                .AddTrigger(t =>
                {
                    t.ForJob(RuntimeSettingsRefreshJob.Key)
                        .WithSimpleSchedule(s => s.WithInterval(RuntimeSettingsRefreshJob.Interval).RepeatForever())
                        .StartAt(DateTimeOffset.UtcNow + RuntimeSettingsRefreshJob.Interval);
                });

            // the first refresh runs on startup (Program), before the server handles requests
            options
                .AddJob<TokenCertificateRefreshJob>(j => j.WithIdentity(TokenCertificateRefreshJob.Key))
                .AddTrigger(t =>
                {
                    t.ForJob(TokenCertificateRefreshJob.Key)
                        .WithSimpleSchedule(s => s.WithInterval(TokenCertificateRefreshJob.Interval).RepeatForever())
                        .StartAt(DateTimeOffset.UtcNow + TokenCertificateRefreshJob.Interval);
                });
        });

        // runs the scheduler, so the jobs above (and OpenIddict's pruning) run at all
        services.AddQuartzHostedService(options => options.WaitForJobsToComplete = true);

        // authentication options, also used by OpenIddict
        services
            .AddOptions<AuthenticationOptions>()
            .BindConfiguration(AuthenticationOptions.Section)
            .ValidateDataAnnotations()
            .ValidateOnStart();

        var authOptions = configuration.GetRequiredSection(AuthenticationOptions.Section).Get<AuthenticationOptions>()
            ?? throw new OptionsValidationException(
                AuthenticationOptions.Section,
                typeof(AuthenticationOptions),
                ["Missing section."]
            );

        // add OpenIddict
        services
            .AddOpenIddict()
            .AddCore(options =>
            {
                options.UseEntityFrameworkCore().UseDbContext<ApplicationDbContext>();
                // any port on the CLI's loopback redirect
                options.ReplaceApplicationManager(typeof(LoopbackRedirectApplicationManager<>));

                // Enable Quartz.NET integration.
                options.UseQuartz();
            })
            .AddServer(options =>
            {
                options
                    .SetAuthorizationEndpointUris("/connect/authorize")
                    .SetDeviceAuthorizationEndpointUris("/connect/device")
                    .SetEndSessionEndpointUris("/connect/logout")
                    .SetEndUserVerificationEndpointUris("/connect/verify")
                    .SetRevocationEndpointUris("/connect/revoke")
                    .SetTokenEndpointUris("/connect/token")
                    .SetUserInfoEndpointUris("/connect/userinfo");

                options
                    .AllowClientCredentialsFlow()
                    .AllowAuthorizationCodeFlow()
                    .RequireProofKeyForCodeExchange()
                    // credible login without a browser (SSH, containers)
                    .AllowDeviceAuthorizationFlow()
                    .AllowRefreshTokenFlow();

                // clients authenticate with a key pair (private_key_jwt), not a secret
                options.UseClientKeyAuthentication();
                // or with a CI job's id token that matches one of the client's federated credentials
                options.UseFederatedClientAuthentication();

                AddCertificates(options, authOptions);

                options.RegisterScopes(
                    Scopes.Email,
                    Scopes.Profile,
                    Scopes.Roles,
                    Scopes.OfflineAccess,
                    SharedGlobals.Scopes.Api,
                    SharedGlobals.Scopes.Admin
                );

                options
                    .UseAspNetCore()
                    .EnableAuthorizationEndpointPassthrough()
                    .EnableEndSessionEndpointPassthrough()
                    .EnableEndUserVerificationEndpointPassthrough()
                    .EnableStatusCodePagesIntegration()
                    .EnableTokenEndpointPassthrough();
            })
            .AddValidation(options =>
            {
                options.UseLocalServer();
                options.UseAspNetCore();
            });
        services.AddHostedService<RegisterClientStartupService>();

        // generated token certificates, for the ones that aren't configured
        services.TryAddSingleton(TimeProvider.System);
        services.AddSingleton<TokenCertificateChanges>();
        services.AddSingleton<TokenCertificateStore>();
        services.AddSingleton<IConfigureOptions<OpenIddictServerOptions>, TokenCertificateServerOptions>();
        services.AddSingleton<
            IOptionsChangeTokenSource<OpenIddictServerOptions>,
            TokenCertificateChanges.ServerSource
        >();
        services.AddSingleton<
            IOptionsChangeTokenSource<OpenIddictValidationOptions>,
            TokenCertificateChanges.ValidationSource
        >();

        // add authentication
        // OpenIddictValidationAspNetCoreDefaults.AuthenticationScheme
        var authBuilder = services.AddAuthentication();

        if (authOptions.AzureAd.IsEnabled)
        {
            authBuilder.AddOpenIdConnect("AzureAD", "Azure AD", options =>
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
        services.AddScoped<AdminUserService>();

        services.AddHostedService<LogAdminTokenStartupService>();
        services.AddHostedService<RolesStartupService>();

        return services;
    }

    public static IServiceCollection AddFeatureHandlers(
        this IServiceCollection services,
        params IEnumerable<Assembly> assemblies
    )
    {
        var requestHandlerType = typeof(IRequestHandler);

        var handlerTypes = assemblies
            .SelectMany(a => a.DefinedTypes)
            .Where(info => info.IsClass && requestHandlerType.IsAssignableFrom(info));

        foreach (var handlerType in handlerTypes)
        {
            services.AddScoped(handlerType);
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

    private static void AddCertificates(OpenIddictServerBuilder options, AuthenticationOptions authOptions)
    {
        // the certificates that aren't configured are generated and added by TokenCertificateServerOptions
        const string section = AuthenticationOptions.Section;

        if (authOptions.EncryptionCertificate.IsConfigured)
        {
            options.AddEncryptionCertificate(
                CertificateLoader.Load(authOptions.EncryptionCertificate, $"{section}:EncryptionCertificate")
            );
        }

        if (authOptions.SigningCertificate.IsConfigured)
        {
            options.AddSigningCertificate(
                CertificateLoader.Load(authOptions.SigningCertificate, $"{section}:SigningCertificate")
            );
        }
    }
}
