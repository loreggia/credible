using Credible.Server.Authentication;
using Credible.Server.Authorization;
using Credible.Server.DataAccess;
using Credible.Server.DataAccess.Entities;
using Credible.Server.DataAccess.ProviderContexts;
using Credible.Server.Infrastructure;
using Credible.Server.Infrastructure.Email;
using Credible.Server.Infrastructure.Swagger;
using Credible.Server.Services;
using Credible.Shared;
using MediatR;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Identity.UI.Services;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.Options;
using OpenIddict.Abstractions;
using OpenIddict.Validation.AspNetCore;
using Quartz;
using Serilog;
using Serilog.Events;
using Serilog.Formatting.Compact;
using static OpenIddict.Abstractions.OpenIddictConstants;
using AuthenticationOptions = Credible.Server.Authentication.AuthenticationOptions;

namespace Credible.Server;

public static class Program
{
    public static int Main(string[] args)
    {
        Log.Logger = new LoggerConfiguration()
            .ConfigureLogger()
            .CreateLogger();

        try
        {
            WebApplication.CreateBuilder(args)
                .ConfigureHost()
                .ConfigureServices()
                .Build()
                .ConfigureApp()
                .Run();

            return 0;
        }
        catch (AggregateException ex)
            when (ex.InnerExceptions.All(iex => iex is OptionsValidationException))
        {
            foreach (var iex in ex.InnerExceptions)
            {
                var validationEx = (OptionsValidationException)iex;
                foreach (var failure in validationEx.Failures)
                {
                    Log.Error(failure);
                }
            }
        }
        catch (OptionsValidationException ex)
        {
            foreach (var failure in ex.Failures)
            {
                Log.Error(failure);
            }
        }
        catch (Exception ex)
        {
            // https://stackoverflow.com/questions/70247187/microsoft-extensions-hosting-hostfactoryresolverhostinglistenerstopthehostexce
            if (ex.GetType().Name.EndsWith("StopTheHostException"))
            {
                return 0;
            }

            Log.Error(ex, "Unhandled exception");
        }

        return 1;
    }

    private static WebApplication ConfigureApp(this WebApplication app)
    {
        using var startupScope = app.Services.CreateScope();
        var dbContext = startupScope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
        dbContext.Database.Migrate();

        // Configure the HTTP request pipeline.
        if (app.Environment.IsDevelopment())
        {
            app.UseWebAssemblyDebugging();
        }
        else
        {
            app.UseExceptionHandler("/Error");
            // The default HSTS value is 30 days. You may want to change this for production scenarios, see https://aka.ms/aspnetcore-hsts.
            app.UseHsts();
        }

        app.UseSerilogRequestLogging();

        app.UseMiddleware<UnhandledExceptionMiddleware>();

        app.UseHttpsRedirection();

        app.UseSwaggerDefault();

        app.UseBlazorFrameworkFiles();
        app.UseStaticFiles();

        app.UseRouting();

        app.UseAuthentication();
        app.UseAuthorization();

        app.UseEndpoints(options =>
        {
            options.MapRazorPages();
            options.MapControllers();
            options.MapFallbackToFile("index.html");
        });

        return app;
    }

    private static WebApplicationBuilder ConfigureHost(this WebApplicationBuilder builder)
    {
        builder.Host.UseSerilog((ctx, config) =>
        {
            config
                .ReadFrom.Configuration(ctx.Configuration)
                .ConfigureLogger();
        }, true);
        return builder;
    }

    private static LoggerConfiguration ConfigureLogger(this LoggerConfiguration config)
    {
        return config
            .MinimumLevel.Warning()
            .MinimumLevel.Override("Microsoft.Hosting.Lifetime", LogEventLevel.Information)
            .Enrich.FromLogContext()
            .WriteTo.Console()
            .WriteTo.File(new CompactJsonFormatter(), Path.Combine("logs", "log.txt"));
    }

    private static WebApplicationBuilder ConfigureServices(this WebApplicationBuilder builder)
    {
        var services = builder.Services;
        var configuration = builder.Configuration;

        services.AddControllersWithViews();
        services.AddRazorPages();

        services.AddOptions<AuthenticationOptions>()
            .BindConfiguration(AuthenticationOptions.Section)
            .ValidateDataAnnotations()
            .ValidateOnStart();

        services.AddOptions<DbOptions>()
            .BindConfiguration(DbOptions.Section)
            .ValidateDataAnnotations()
            .ValidateOnStart();

        var dbOptions = configuration
            .GetRequiredSection(DbOptions.Section)
            .Get<DbOptions>();

        switch (dbOptions.Provider)
        {
            case DbProviderType.Sqlite:
                services.AddDbContext<ApplicationDbContext, SqliteDbContext>();
                break;

            case DbProviderType.SqlServer:
                services.AddDbContext<ApplicationDbContext, SqlServerDbContext>();
                break;

            case DbProviderType.PostgreSql:
                services.AddDbContext<ApplicationDbContext, PostgreSqlDbContext>();
                break;

            default:
                throw new ArgumentOutOfRangeException(nameof(dbOptions.Provider), "Invalid db provider.");
        }

        services.AddOptions<EmailOptions>()
            .BindConfiguration(EmailOptions.Section)
            .ValidateDataAnnotations()
            .ValidateOnStart();

        var emailOptions = configuration
            .GetRequiredSection(EmailOptions.Section)
            .Get<EmailOptions>();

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

        services.AddDefaultIdentity<UserEntity>(options =>
            {
                options.SignIn.RequireConfirmedAccount = true;
                options.User.RequireUniqueEmail = true;

                options.ClaimsIdentity.UserNameClaimType = Claims.Name;
                options.ClaimsIdentity.UserIdClaimType = Claims.Subject;
                options.ClaimsIdentity.RoleClaimType = Claims.Role;
            })
            .AddRoles<RoleEntity>()
            .AddEntityFrameworkStores<ApplicationDbContext>()
            .AddDefaultTokenProviders();

        services.AddQuartz(options =>
        {
            options.UseMicrosoftDependencyInjectionJobFactory();
            options.UseSimpleTypeLoader();
            options.UseInMemoryStore();
        });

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

        services.AddSingleton<UnhandledExceptionMiddleware>();

        var authOptions = configuration
            .GetRequiredSection(AuthenticationOptions.Section)
            .Get<AuthenticationOptions>();
        var authBuilder = services.AddAuthentication(OpenIddictValidationAspNetCoreDefaults.AuthenticationScheme);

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

        services.AddSwaggerDefault(configuration, new[] { typeof(Program).Assembly });

        services.AddMediatR(typeof(Program).Assembly);

        services.AddHttpContextAccessor();
        services.TryAddScoped<IClaimsPrincipalAccessor, HttpContextClaimsPrincipalAccessor>();
        services.AddScoped<IUserClaimsPrincipalFactory<UserEntity>, IdentityUserClaimsPrincipalFactory>();

        services.AddTransient<IStartupFilter, RolesStartupFilter>();

        services.AddScoped<IFolderService, FolderService>();
        services.AddScoped<IPermissionService, PermissionService>();

        return builder;
    }
}
