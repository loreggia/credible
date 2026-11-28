using Asp.Versioning;

namespace Credible.Server.Infrastructure.OpenApi;

public static class ServiceCollectionExtensions
{
    /// <summary>
    /// The API versions there are, each with its own OpenAPI document. The first is the default.
    /// </summary>
    public static readonly ApiVersion[] ApiVersions = [new(1, 0)];

    private const string GroupNameFormat = "'v'VVV";

    /// <summary>
    /// Registers default OpenApi generation services, with one document per API version.
    /// </summary>
    /// <remarks>
    /// Asp.Versioning.OpenApi (<c>AddApiVersioning().AddOpenApi()</c> + <c>MapOpenApi().WithDocumentPerVersion()</c>) has no release
    /// for Microsoft.OpenApi 3 / ASP.NET Core 11 yet, so the documents are registered here instead.
    /// </remarks>
    public static IServiceCollection AddCredibleOpenApi(this IServiceCollection services)
    {
        services
            .AddApiVersioning(c =>
            {
                c.ReportApiVersions = true;
                c.AssumeDefaultVersionWhenUnspecified = true;
                c.DefaultApiVersion = ApiVersions[0];
                // All routes use the api/v{apiVersion:apiVersion}/... segment, so only read the version from the URL.
                c.ApiVersionReader = new UrlSegmentApiVersionReader();
            })
            .AddApiExplorer(options =>
            {
                // the group name is the document name, e.g. "v1"
                options.GroupNameFormat = GroupNameFormat;
                options.SubstituteApiVersionInUrl = true;
            });

        foreach (var version in ApiVersions)
        {
            // a single call site, which the XML comment source generator intercepts for every document
            services.AddOpenApi(version.ToString(GroupNameFormat), options =>
            {
                options.AddDocumentTransformer<ApiVersionTransformer>();
                options.AddOperationTransformer<ApiVersionTransformer>();
                options.AddDocumentTransformer<AuthTransformer>();
                //options.AddDocumentTransformer<BearerSecuritySchemeTransformer>();
                //options.AddSchemaTransformer<EnumSchemaTransformer>();
                //options.AddOperationTransformer<BearerSecurityRequirementTransformer>();
                //options.AddSchemaTransformer<SemanticVersionSchemaTransformer>();
            });
        }

        return services;
    }
}
