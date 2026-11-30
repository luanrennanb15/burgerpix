using Microsoft.AspNetCore.OpenApi;
using Microsoft.OpenApi;

namespace BurgerPix.Api.Infrastructure;

/// <summary>
/// Adiciona o esquema "Bearer" no documento OpenAPI, para aparecer o botão "Authorize"
/// no Swagger UI e dar para testar as rotas protegidas colando o token.
/// </summary>
internal sealed class BearerSecuritySchemeTransformer : IOpenApiDocumentTransformer
{
    public Task TransformAsync(OpenApiDocument document, OpenApiDocumentTransformerContext context, CancellationToken cancellationToken)
    {
        document.Info = new OpenApiInfo
        {
            Title = "BurgerPix API",
            Version = "v1",
            Description = "API da hamburgueria BurgerPix: cardápio, pedidos e pagamentos Pix integrados ao gateway Juntos Se Faz (staging).",
        };

        document.Components ??= new OpenApiComponents();
        document.Components.SecuritySchemes ??= new Dictionary<string, IOpenApiSecurityScheme>();
        document.Components.SecuritySchemes["Bearer"] = new OpenApiSecurityScheme
        {
            Type = SecuritySchemeType.Http,
            Scheme = "bearer",
            BearerFormat = "JWT",
            Description = "Cole o token devolvido por /api/auth/login.",
        };

        document.Security ??= [];
        document.Security.Add(new OpenApiSecurityRequirement
        {
            [new OpenApiSecuritySchemeReference("Bearer", document)] = [],
        });

        return Task.CompletedTask;
    }
}
