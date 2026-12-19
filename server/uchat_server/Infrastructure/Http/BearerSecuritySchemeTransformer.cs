using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.OpenApi;
using Microsoft.OpenApi.Models;
using uchat_server.Infrastructure.Security;

namespace uchat_server.Infrastructure.Http;

internal sealed class BearerSecuritySchemeTransformer(IAuthenticationSchemeProvider authenticationSchemeProvider)
    : IOpenApiDocumentTransformer
{
    public async Task TransformAsync(
        OpenApiDocument document,
        OpenApiDocumentTransformerContext context,
        CancellationToken cancellationToken)
    {
        var schemes = await authenticationSchemeProvider.GetAllSchemesAsync();
        if (schemes.All(s => s.Name != SessionTokenAuthenticationHandler.SchemeName))
        {
            return;
        }

        var bearerScheme = new OpenApiSecurityScheme
        {
            Type = SecuritySchemeType.Http,
            Scheme = "bearer",
            In = ParameterLocation.Header,
            Description = "Bearer session token",
        };

        document.Components ??= new OpenApiComponents();
        document.Components.SecuritySchemes[SessionTokenAuthenticationHandler.SchemeName] = bearerScheme;

        var requirement = new OpenApiSecurityRequirement
        {
            [new OpenApiSecurityScheme
            {
                Reference = new OpenApiReference
                {
                    Id = SessionTokenAuthenticationHandler.SchemeName,
                    Type = ReferenceType.SecurityScheme,
                },
            }] = Array.Empty<string>(),
        };

        foreach (var operation in document.Paths.Values.SelectMany(p => p.Operations.Values))
        {
            operation.Security.Add(requirement);
        }
    }
}
