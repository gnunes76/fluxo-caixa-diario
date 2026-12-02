using FluxoCaixa.Comum;
using FluxoCaixa.Lancamentos.Api.Dados;
using FluxoCaixa.Lancamentos.Api.Dominio;
using FluxoCaixa.Lancamentos.Api.Mensageria;
using Microsoft.OpenApi.Models;
using Npgsql;
using System.Security.Claims;

var builder = WebApplication.CreateBuilder(args);

builder.Logging.ClearProviders();
builder.Logging.AddJsonConsole(); // logs estruturados, coletados pela plataforma

builder.Services.AddSingleton(NpgsqlDataSource.Create(builder.Configuration.GetConnectionString("Lancamentos")!));
builder.Services.AddSingleton<RepositorioLancamentos>();
builder.Services.AddHostedService<PublicadorOutbox>();
builder.Services.AddAutenticacaoFluxoCaixa(builder.Configuration);
builder.Services.AddHealthChecks();
builder.Services.AddEndpointsApiExplorer();
builder.Services.AddSwaggerGen(c =>
{
    c.SwaggerDoc("v1", new OpenApiInfo { Title = "API de Lançamentos", Version = "v1" });
    var esquema = new OpenApiSecurityScheme
    {
        Type = SecuritySchemeType.Http, Scheme = "bearer", BearerFormat = "JWT",
        Reference = new OpenApiReference { Type = ReferenceType.SecurityScheme, Id = "Bearer" }
    };
    c.AddSecurityDefinition("Bearer", esquema);
    c.AddSecurityRequirement(new OpenApiSecurityRequirement { [esquema] = Array.Empty<string>() });
});

var app = builder.Build();

app.UseAuthentication();
app.UseAuthorization();
app.MapHealthChecks("/health");

if (app.Environment.IsDevelopment())
{
    app.UseSwagger();
    app.UseSwaggerUI();
    // Emissor de token SÓ para rodar localmente (ADR-0006). Em produção o token vem do provedor OIDC.
    app.MapPost("/dev/token", (TokenDevRequest r, IConfiguration cfg) =>
        Results.Ok(new { token = Autenticacao.GerarTokenDev(cfg, r.ComercianteId) }));
}

var lancamentos = app.MapGroup("/lancamentos").RequireAuthorization();

lancamentos.MapPost("/", async (NovoLancamentoRequest req, ClaimsPrincipal usuario, RepositorioLancamentos repo) =>
{
    var agora = DateTime.UtcNow;
    var (lancamento, erros) = Lancamento.Criar(usuario.ComercianteId(), req.Tipo, req.Valor, req.DataCompetencia,
        req.Descricao, DateOnly.FromDateTime(agora), agora);
    if (lancamento is null)
        return Results.ValidationProblem(new Dictionary<string, string[]> { ["lancamento"] = erros.ToArray() });

    await repo.GravarAsync(lancamento, lancamento.ParaEvento());
    return Results.Created($"/lancamentos/{lancamento.Id}", new
    {
        lancamento.Id, lancamento.Tipo, lancamento.Valor, lancamento.DataCompetencia,
        lancamento.Descricao, CriadoEm = lancamento.CriadoEmUtc
    });
});

lancamentos.MapGet("/{id:guid}", async (Guid id, ClaimsPrincipal usuario, RepositorioLancamentos repo) =>
    await repo.ObterAsync(usuario.ComercianteId(), id) is { } l ? Results.Ok(l.ParaResposta()) : Results.NotFound());

lancamentos.MapGet("/", async (DateOnly data, ClaimsPrincipal usuario, RepositorioLancamentos repo) =>
    Results.Ok((await repo.ListarDoDiaAsync(usuario.ComercianteId(), data)).Select(l => l.ParaResposta())));

app.Run();

public sealed record NovoLancamentoRequest(TipoLancamento Tipo, decimal Valor, DateOnly DataCompetencia, string? Descricao);
public sealed record TokenDevRequest(string ComercianteId);
