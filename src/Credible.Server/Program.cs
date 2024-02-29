using Credible.Server.Authentication;
using Credible.Server.DataAccess;
using Credible.Server.Extensions;
using Credible.Server.Infrastructure;
using Credible.Server.Infrastructure.Behaviors;
using Credible.Server.Infrastructure.Swagger;
using Credible.Server.Services;
using Credible.Transforms.Extensions;
using Microsoft.AspNetCore.HttpOverrides;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.Options;
using Serilog;

namespace Credible.Server;

public static class Program
{
    public static int Main(string[] args)
    {
        Log.Logger = new LoggerConfiguration()
            .ConfigureDefault()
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
                    Log.Error("Invalid configuration: {error}", failure);
                }
            }
        }
        catch (OptionsValidationException ex)
        {
            foreach (var failure in ex.Failures)
            {
                Log.Error("Invalid configuration: {error}", failure);
            }
        }
        catch (HostAbortedException)
        {
            return 0;
        }
        catch (Exception ex)
        {
            Log.Error(ex, "Unhandled exception");
        }

        return 1;
    }

    private static WebApplication ConfigureApp(this WebApplication app)
    {
        using var startupScope = app.Services.CreateScope();
        var dbContext = startupScope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
        dbContext.Database.Migrate();
        var httpOptions = startupScope.ServiceProvider.GetRequiredService<IOptions<HttpOptions>>();

        // Configure the HTTP request pipeline.
        app.UseForwardedHeaders();

        if (app.Environment.IsDevelopment())
        {
            app.UseWebAssemblyDebugging();
        }
        else
        {
            app.UseExceptionHandler("/Error");

            if (httpOptions.Value.EnableHsts)
            {
                // The default HSTS value is 30 days. You may want to change this for production scenarios, see https://aka.ms/aspnetcore-hsts.
                app.UseHsts();
            }
        }

        app.UseSerilogRequestLogging();

        app.UseMiddleware<UnhandledExceptionMiddleware>();

        if (httpOptions.Value.EnableHttpsRedirection)
        {
            app.UseHttpsRedirection();
        }

        app.UseSwaggerDefault();

        app.UseBlazorFrameworkFiles();
        app.UseStaticFiles();

        app.UseRouting();

        app.UseAuthentication();
        app.UseAuthorization();

        app.MapRazorPages();
        app.MapControllers();
        app.MapFallbackToFile("index.html");

        return app;
    }

    private static WebApplicationBuilder ConfigureHost(this WebApplicationBuilder builder)
    {
        builder.Host.UseSerilog((ctx, config) =>
        {
            config
                .ReadFrom.Configuration(ctx.Configuration)
                .ConfigureDefault();
        }, true);
        return builder;
    }

    private static WebApplicationBuilder ConfigureServices(this WebApplicationBuilder builder)
    {
        var services = builder.Services;
        var configuration = builder.Configuration;

        var serverAssembly = typeof(Program).Assembly;

        services.AddControllersWithViews(x => x.ModelBinderProviders.Insert(0, new MultipartJsonModelBinderProvider()));
        services.AddRazorPages();

        services.AddOptions<HttpOptions>().BindConfiguration(HttpOptions.Section).ValidateDataAnnotations().ValidateOnStart();
        services.Configure<ForwardedHeadersOptions>(x => x.ForwardedHeaders = ForwardedHeaders.XForwardedFor | ForwardedHeaders.XForwardedProto);

        services.AddCredibleDatabase(configuration);

        services.AddCredibleIdentity(configuration);

        services.AddTransforms();

        services.AddSingleton<UnhandledExceptionMiddleware>();

        services.AddSwaggerDefault(configuration, new[] { serverAssembly });

        services.AddMediatR(options =>
        {
            options.RegisterServicesFromAssembly(serverAssembly);
            options.AddOpenBehavior(typeof(ValidationBehavior<,>));
        });
        services.AddRequestValidation(serverAssembly);

        services.AddHttpContextAccessor();
        services.TryAddScoped<IClaimsPrincipalAccessor, HttpContextClaimsPrincipalAccessor>();

        services.AddScoped<IFolderService, FolderService>();
        services.AddScoped<IPermissionService, PermissionService>();
        services.AddScoped<IOneTimeTokenService, OneTimeTokenService>();

        return builder;
    }
}
