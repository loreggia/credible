using System.Configuration;
using System.Reflection;
using Credible.Server.Authentication;
using Credible.Shared;
using Microsoft.AspNetCore.Mvc.ApiExplorer;
using Microsoft.Extensions.Options;
using Microsoft.Extensions.PlatformAbstractions;
using Microsoft.OpenApi.Models;
using Swashbuckle.AspNetCore.SwaggerGen;
using Swashbuckle.AspNetCore.SwaggerUI;

namespace Credible.Server.Infrastructure.Swagger;

public static class Extensions
{
    /// <summary>
    /// Registers services required for adding a versioned swagger instance.
    /// </summary>
    /// <param name="services">The services.</param>
    /// <param name="configuration">The application configuration.</param>
    /// <param name="namespaceRoot">If specified, the namespace part after this value is prepended to a schema name.</param>
    /// <param name="controllerAssemblies">Assemblies containing controllers (used for XML comment parsing).</param>
    /// <returns></returns>
    public static IServiceCollection AddSwaggerDefault(this IServiceCollection services, IConfiguration configuration, Assembly[] controllerAssemblies, string? namespaceRoot = "Models")
    {
        var authOptions = configuration.GetSection(AuthenticationOptions.Section)
            .Get<AuthenticationOptions>()
            ?? throw new ConfigurationErrorsException($"Missing {nameof(AuthenticationOptions)} at {AuthenticationOptions.Section}.");

        services.AddApiVersioning(c =>
        {
            c.ReportApiVersions = true;
            c.AssumeDefaultVersionWhenUnspecified = true;
            c.DefaultApiVersion = new ApiVersion(1, 0);
        });

        services.AddVersionedApiExplorer(
            options =>
            {
                // add the versioned api explorer, which also adds IApiVersionDescriptionProvider service
                // note: the specified format code will format the version as "'v'major[.minor][-status]"
                options.GroupNameFormat = "'v'VVV";

                // note: this option is only necessary when versioning by url segment. the SubstitutionFormat
                // can also be used to control the format of the API version in route templates
                options.SubstituteApiVersionInUrl = true;
            });
        services.AddTransient<IConfigureOptions<SwaggerGenOptions>, ConfigureSwaggerOptions>();

        var basePath = PlatformServices.Default.Application.ApplicationBasePath;

        services.AddSwaggerGen(options =>
        {
            // use a type's full name as schema ID to prevent name conflicts
            options.CustomSchemaIds(t => t.GetSchemaTypeName(namespaceRoot));

            // add a custom operation filter which sets default values
            options.OperationFilter<SwaggerDefaultValues>();

            // add authorization filter
            options.OperationFilter<AuthorizeCheckOperationFilter>();

            // integrate xml comments
            foreach (var assembly in controllerAssemblies)
            {
                var fileName = assembly.GetName().Name + ".xml";
                var xmlCommentsFilePath = Path.Combine(basePath, fileName);

                if (File.Exists(xmlCommentsFilePath))
                {
                    options.IncludeXmlComments(xmlCommentsFilePath);
                }
            }

            options.EnableAnnotations();
            options.SupportNonNullableReferenceTypes();
            options.DescribeAllParametersInCamelCase();

            // add authentication
            options.AddSecurityDefinition("oidc", new OpenApiSecurityScheme
            {
                Type = SecuritySchemeType.OpenIdConnect,
                OpenIdConnectUrl = new Uri($"{authOptions.Authority}/.well-known/openid-configuration")
            });
        });

        return services;
    }

    /// <summary>
    /// Persist authorization in local storage.
    /// </summary>
    public static void PersistAuthorization(this SwaggerUIOptions options)
    {
        options.ConfigObject.AdditionalItems["persistAuthorization"] = true;
    }

    /// <summary>
    /// Adds a swagger instance with version support at the route "/docs" to the application.
    /// </summary>
    /// <param name="app">The app builder.</param>
    public static IApplicationBuilder UseSwaggerDefault(this IApplicationBuilder app)
    {
        using var scope = app.ApplicationServices.CreateScope();
        var provider = scope.ServiceProvider.GetRequiredService<IApiVersionDescriptionProvider>();
        var authOptions = scope.ServiceProvider.GetRequiredService<IOptions<AuthenticationOptions>>();

        app.UseSwagger(c =>
        {
            c.RouteTemplate = "docs/{documentName}/swagger.json";
        });
        app.UseSwaggerUI(c =>
        {
            c.RoutePrefix = "docs";

            // build a swagger endpoint for each discovered API version
            foreach (var description in provider.ApiVersionDescriptions)
            {
                c.SwaggerEndpoint($"{description.GroupName}/swagger.json", description.GroupName.ToUpperInvariant());
            }

            c.OAuthClientId(authOptions.Value.UiClientId);
            c.OAuthScopes(Globals.Scopes.Admin, Globals.Scopes.Api);
            c.OAuthUsePkce();
            c.PersistAuthorization();
        });

        return app;
    }

    private static string GetSchemaTypeName(this Type type, string? namespaceRoot)
    {
        var result = type.Name;

        if (type.IsGenericType)
        {
            result = result[..result.IndexOf('`')];
        }

        // prefix declaring type names
        while (type.DeclaringType != null)
        {
            result = $"{type.DeclaringType.Name}.{result}";
            type = type.DeclaringType;
        }

        // prefix namespace part
        if (namespaceRoot != null)
        {
            var rootIndex = type.Namespace?.LastIndexOf(namespaceRoot);
            var nsIndex = (rootIndex ?? 0) + namespaceRoot.Length + 1;

            if (rootIndex >= 0 && type.Namespace!.Length > nsIndex)
            {
                result = $"{type.Namespace[nsIndex..]}.{result}";
            }
        }

        if (type.IsGenericType)
        {
            var genericTypeNames = string.Join(", ", type.GenericTypeArguments.Select(t => t.GetSchemaTypeName(namespaceRoot)));
            result += $"<{genericTypeNames}>";
        }

        return result;
    }
}
