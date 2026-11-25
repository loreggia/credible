using Credible.Server.Authentication;
using Credible.Shared;
using Microsoft.AspNetCore.OpenApi;
using Microsoft.Extensions.Options;
using Microsoft.OpenApi;

namespace Credible.Server.Infrastructure.OpenApi;

public class AuthTransformer : IOpenApiDocumentTransformer
{
    private readonly IOptions<AuthenticationOptions> _authOptions;

    public AuthTransformer(IOptions<AuthenticationOptions> authOptions)
    {
        _authOptions = authOptions;
    }

    public Task TransformAsync(
        OpenApiDocument document,
        OpenApiDocumentTransformerContext context,
        CancellationToken cancellationToken
    )
    {
        document.Components ??= new OpenApiComponents();
        document.Components.SecuritySchemes ??= new Dictionary<string, IOpenApiSecurityScheme>();
        document.Components.SecuritySchemes["oidc"] = new OpenApiSecurityScheme
        {
            Type = SecuritySchemeType.OpenIdConnect,
            OpenIdConnectUrl = new Uri($"{_authOptions.Value.Authority}/.well-known/openid-configuration"),
        };

        document.Security ??= new List<OpenApiSecurityRequirement>();
        document.Security.Add(
            new OpenApiSecurityRequirement
            {
                [new OpenApiSecuritySchemeReference("oidc")] = [SharedGlobals.Scopes.Admin, SharedGlobals.Scopes.Api],
            }
        );

        return Task.CompletedTask;
    }
}
