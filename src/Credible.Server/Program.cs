using Credible.Server.Authentication;
using Credible.Server.Authentication.TokenCertificates;
using Credible.Server.DataAccess;
using Credible.Server.Encryption;
using Credible.Server.Extensions;
using Credible.Server.Features.Secrets;
using Credible.Server.Infrastructure;
using Credible.Server.Infrastructure.Configuration;
using Credible.Server.Infrastructure.Email;
using Credible.Server.Infrastructure.Localization;
using Credible.Server.Infrastructure.OpenApi;
using Credible.Server.Infrastructure.Transport;
using Credible.Server.Services;
using Credible.Shared;
using Credible.Transforms.Extensions;
using FluentValidation;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.AspNetCore.HttpOverrides;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.Options;
using Scalar.AspNetCore;
using HttpOptions = Credible.Server.Infrastructure.HttpOptions;

try
{
    var builder = WebApplication.CreateBuilder(args);

    builder.AddServiceDefaults();

    // configure services
    var services = builder.Services;
    var configuration = builder.Configuration;

    var serverAssembly = typeof(Program).Assembly;

    // the settings administrators change at runtime: after the configuration files, before the environment
    var runtimeSettings = configuration.AddRuntimeSettings();
    services.AddSingleton(runtimeSettings);
    services.AddScoped<RuntimeSettingsLoader>();

    // in the database, so all instances share the keys and they survive restarts; encrypted with the KEK
    services.AddDataProtection().SetApplicationName("Credible").PersistKeysToDbContext<ApplicationDbContext>();

    // the sensitive data in the database is encrypted with a key kept outside of it
    services.AddCredibleEncryption();

    services.AddControllersWithViews().AddCredibleApiJson();

    // sensitive values sealed between the clients and the server, so proxies can't read them
    services.AddCredibleTransportEncryption();
    services.AddRazorPages();

    services
        .AddOptions<SecretsOptions>()
        .BindConfiguration(SecretsOptions.Section)
        .ValidateDataAnnotations()
        .ValidateOnStart();
    services
        .AddOptions<HttpOptions>()
        .BindConfiguration(HttpOptions.Section)
        .ValidateDataAnnotations()
        .ValidateOnStart();
    services.Configure<ForwardedHeadersOptions>(x =>
        x.ForwardedHeaders = ForwardedHeaders.XForwardedFor | ForwardedHeaders.XForwardedProto
    );

    services.AddCredibleOpenApi();

    services.AddCredibleDatabase(configuration);

    services.AddCredibleIdentity(configuration);

    // the language of the pages and messages
    services.AddCredibleLocalization();

    services.AddTransforms();

    services.AddSingleton<UnhandledExceptionMiddleware>();

    services.AddFeatureHandlers(serverAssembly);
    services.AddValidatorsFromAssembly(serverAssembly);

    services.AddHttpContextAccessor();
    services.TryAddScoped<IClaimsPrincipalAccessor, HttpContextClaimsPrincipalAccessor>();

    services.AddScoped<IFolderService, FolderService>();
    services.AddScoped<IPermissionService, PermissionService>();
    services.AddScoped<ISecretValueResolver, SecretValueResolver>();
    services.AddSingleton<SecretExpiries>();

    // configure app
    var app = builder.Build();

    using var startupScope = app.Services.CreateScope();
    var dbContext = startupScope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
    dbContext.Database.Migrate();

    // before any encrypted data is read; refuses to start if the configured keys can't decrypt it
    await startupScope.ServiceProvider.GetRequiredService<DataKeyRing>().InitializeAsync();

    // encrypts what was stored before a KEK was configured
    await startupScope.ServiceProvider.GetRequiredService<ExistingDataEncryptor>().EncryptAsync();

    // before the options are first read, so they have the database values
    await startupScope.ServiceProvider.GetRequiredService<RuntimeSettingsLoader>().LoadAsync();

    // load or generate the token certificates before OpenIddict needs them
    await startupScope.ServiceProvider.GetRequiredService<TokenCertificateStore>().RefreshAsync();

    var httpOptions = startupScope.ServiceProvider.GetRequiredService<IOptions<HttpOptions>>();

    // Configure the HTTP request pipeline.
    app.UseForwardedHeaders();

    if (!app.Environment.IsDevelopment())
    {
        app.UseExceptionHandler("/Error");

        if (httpOptions.Value.EnableHsts)
        {
            // The default HSTS value is 30 days. You may want to change this for production scenarios, see https://aka.ms/aspnetcore-hsts.
            app.UseHsts();
        }
    }

    // before the middleware that turns exceptions into messages
    app.UseRequestLocalization();

    app.UseMiddleware<UnhandledExceptionMiddleware>();
    app.UseMiddleware<TransportSessionMiddleware>();

    if (httpOptions.Value.EnableHttpsRedirection)
    {
        app.UseHttpsRedirection();
    }

    app.UseRouting();

    app.UseAuthentication();
    app.UseAuthorization();

    app.MapDefaultEndpoints();

    // Serves the server's and the UI's static files from the build manifest: fingerprinted URLs are cached for good,
    // the others (e.g. css/Global.css) are revalidated, so a deploy is picked up right away.
    app.MapStaticAssets();

    app.MapRazorPages();
    app.MapControllers();
    // index.html links the current fingerprinted scripts, so browsers must revalidate it as well.
    app.MapFallbackToFile(
        "index.html",
        new StaticFileOptions
        {
            OnPrepareResponse = context => context.Context.Response.Headers.CacheControl = "no-cache",
        }
    );

    // the API docs send the sensitive values in plain text, so only in development
    if (app.Environment.IsDevelopment())
    {
        app.MapOpenApi();
        app.MapScalarApiReference("/docs/", options =>
        {
            options
                .AddPreferredSecuritySchemes("oidc")
                .AddDefaultScopes("oidc", SharedGlobals.Scopes.Admin, SharedGlobals.Scopes.Api);
        });

        // every mail with sample data, to see changes to them without sending any
        app.MapEmailPreviews();
    }

    app.Run();

    return 0;
}
catch (AggregateException ex) when (ex.InnerExceptions.All(iex => iex is OptionsValidationException))
{
    foreach (var iex in ex.InnerExceptions)
    {
        var validationEx = (OptionsValidationException)iex;
        foreach (var failure in validationEx.Failures)
        {
            Console.Error.WriteLine($"Invalid configuration: {failure}");
        }
    }
}
catch (OptionsValidationException ex)
{
    foreach (var failure in ex.Failures)
    {
        Console.Error.WriteLine($"Invalid configuration: {failure}");
    }
}
catch (HostAbortedException)
{
    return 0;
}
catch (Exception ex)
{
    Console.Error.WriteLine($"Unhandled exception: {ex}");
}

return 1;

// make the generated Program class visible for integration testing
public partial class Program;
