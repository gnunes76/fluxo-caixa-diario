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
    public static IServiceCollection AddAutenticacaoFluxoCaixa(this IServiceCollection services, IConfiguration configuracao)
    {
        services.AddAuthentication(JwtBearerDefaults.AuthenticationScheme)
            .AddJwtBearer(opcoes =>
            {
                opcoes.MapInboundClaims = false; // mantém o "sub" com esse nome
                var provedor = configuracao["Jwt:Authority"];
                if (!string.IsNullOrWhiteSpace(provedor))
                {
                    opcoes.Authority = provedor;
                    opcoes.Audience = configuracao["Jwt:Audience"];
                }
                else
                {
                    opcoes.TokenValidationParameters = new TokenValidationParameters
                    {
                        ValidIssuer = configuracao["Jwt:Issuer"],
                        ValidAudience = configuracao["Jwt:Audience"],
                        IssuerSigningKey = ChaveDev(configuracao),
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
    public static string GerarTokenDev(IConfiguration configuracao, string comercianteId) =>
        new JsonWebTokenHandler().CreateToken(new SecurityTokenDescriptor
        {
            Issuer = configuracao["Jwt:Issuer"],
            Audience = configuracao["Jwt:Audience"],
            Expires = DateTime.UtcNow.AddHours(8),
            Claims = new Dictionary<string, object> { ["sub"] = comercianteId },
            SigningCredentials = new SigningCredentials(ChaveDev(configuracao), SecurityAlgorithms.HmacSha256)
        });

    private static SymmetricSecurityKey ChaveDev(IConfiguration configuracao) =>
        new(Encoding.UTF8.GetBytes(configuracao["Jwt:ChaveDev"]
            ?? throw new InvalidOperationException("Configure Jwt:Authority (produção) ou Jwt:ChaveDev (local).")));
}
