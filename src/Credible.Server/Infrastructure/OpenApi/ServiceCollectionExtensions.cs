using Asp.Versioning;

namespace Credible.Server.Infrastructure.OpenApi;

public static class ServiceCollectionExtensions
{
    /// <summary>
    /// Registers default OpenApi generation services.
    /// </summary>
    public static IServiceCollection AddCredibleOpenApi(this IServiceCollection services)
    {
        services
            .AddApiVersioning(c =>
            {
                c.ReportApiVersions = true;
                c.AssumeDefaultVersionWhenUnspecified = true;
                c.DefaultApiVersion = new ApiVersion(1, 0);
            })
            .AddApiExplorer(options =>
            {
                // add the versioned api explorer, which also adds IApiVersionDescriptionProvider service
                // note: the specified format code will format the version as "'v'major[.minor][-status]"
                options.GroupNameFormat = "'v'VVV";

                // note: this option is only necessary when versioning by url segment. the SubstitutionFormat can also be used to control the format
                // of the API version in route templates
                options.SubstituteApiVersionInUrl = true;
            });

        services.AddOpenApi(options =>
        {
            options.AddDocumentTransformer<AuthTransformer>();
            //options.AddDocumentTransformer<BearerSecuritySchemeTransformer>();
            //options.AddSchemaTransformer<EnumSchemaTransformer>();
            //options.AddOperationTransformer<BearerSecurityRequirementTransformer>();
            //options.AddSchemaTransformer<SemanticVersionSchemaTransformer>();
        });

        return services;
    }
}
