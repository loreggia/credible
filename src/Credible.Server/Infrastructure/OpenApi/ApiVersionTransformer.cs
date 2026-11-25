using Asp.Versioning.ApiExplorer;
using Microsoft.AspNetCore.Mvc.ApiExplorer;
using Microsoft.AspNetCore.OpenApi;
using Microsoft.OpenApi;

namespace Credible.Server.Infrastructure.OpenApi;

/// <summary>
/// Puts the API version of a document into its info, and marks the operations of a deprecated version.
/// </summary>
public sealed class ApiVersionTransformer : IOpenApiDocumentTransformer, IOpenApiOperationTransformer
{
    private readonly IApiVersionDescriptionProvider _provider;

    public ApiVersionTransformer(IApiVersionDescriptionProvider provider)
    {
        _provider = provider;
    }

    public Task TransformAsync(
        OpenApiDocument document,
        OpenApiDocumentTransformerContext context,
        CancellationToken cancellationToken
    )
    {
        var description = _provider.ApiVersionDescriptions.FirstOrDefault(d =>
            string.Equals(d.GroupName, context.DocumentName, StringComparison.OrdinalIgnoreCase)
        );

        if (description is not null)
        {
            document.Info.Version = description.ApiVersion.ToString();
        }

        return Task.CompletedTask;
    }

    public Task TransformAsync(
        OpenApiOperation operation,
        OpenApiOperationTransformerContext context,
        CancellationToken cancellationToken
    )
    {
        operation.Deprecated |= context.Description.IsDeprecated;
        return Task.CompletedTask;
    }
}
