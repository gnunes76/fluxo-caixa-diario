using System.Security.Claims;
using System.Text;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.IdentityModel.JsonWebTokens;
using Microsoft.IdentityModel.Tokens;

namespace FluxoCaixa.Comum;

/// <summary>
/// Validação de JWT. Em produção: Jwt:Authority aponta para o provedor OIDC.
/// Localmente (sem Authority): tokens assinados com a chave de desenvolvimento.
/// </summary>
public static class Autenticacao
{
    public static IServiceCollection AddAutenticacaoFluxoCaixa(this IServiceCollection services, IConfiguration cfg)
    {
        services.AddAuthentication(JwtBearerDefaults.AuthenticationScheme)
            .AddJwtBearer(o =>
            {
                o.MapInboundClaims = false; // mantém o "sub" com esse nome
                var authority = cfg["Jwt:Authority"];
                if (!string.IsNullOrWhiteSpace(authority))
                {
                    o.Authority = authority;
                    o.Audience = cfg["Jwt:Audience"];
                }
                else
                {
                    o.TokenValidationParameters = new TokenValidationParameters
                    {
                        ValidIssuer = cfg["Jwt:Issuer"],
                        ValidAudience = cfg["Jwt:Audience"],
                        IssuerSigningKey = ChaveDev(cfg),
                        ValidateIssuer = true,
                        ValidateAudience = true,
                        ValidateLifetime = true,
                        ValidateIssuerSigningKey = true
                    };
                }
            });
        services.AddAuthorization();
        return services;
    }

    /// <summary>O comerciante vem sempre do token, nunca da requisição.</summary>
    public static string ComercianteId(this ClaimsPrincipal usuario) =>
        usuario.FindFirst("sub")?.Value ?? throw new InvalidOperationException("Token sem a claim 'sub'.");

    /// <summary>Somente para o ambiente Development (ver ADR-0006).</summary>
    public static string GerarTokenDev(IConfiguration cfg, string comercianteId) =>
        new JsonWebTokenHandler().CreateToken(new SecurityTokenDescriptor
        {
            Issuer = cfg["Jwt:Issuer"],
            Audience = cfg["Jwt:Audience"],
            Expires = DateTime.UtcNow.AddHours(8),
            Claims = new Dictionary<string, object> { ["sub"] = comercianteId },
            SigningCredentials = new SigningCredentials(ChaveDev(cfg), SecurityAlgorithms.HmacSha256)
        });

    private static SymmetricSecurityKey ChaveDev(IConfiguration cfg) =>
        new(Encoding.UTF8.GetBytes(cfg["Jwt:ChaveDev"]
            ?? throw new InvalidOperationException("Configure Jwt:Authority (produção) ou Jwt:ChaveDev (local).")));
}
