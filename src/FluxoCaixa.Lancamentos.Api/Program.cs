using FluxoCaixa.Comum;
using FluxoCaixa.Lancamentos.Api.Aplicacao;
using FluxoCaixa.Lancamentos.Api.Dados;
using FluxoCaixa.Lancamentos.Api.Dominio;
using FluxoCaixa.Lancamentos.Api.Mensageria;
using Microsoft.OpenApi.Models;
using Npgsql;
using System.Security.Claims;

var builder = WebApplication.CreateBuilder(args);

builder.Logging.ClearProviders();
builder.Logging.AddJsonConsole(); // logs estruturados, coletados pela plataforma

// Composição: cada abstração ligada à sua implementação (o resto do código só conhece as interfaces).
builder.Services.AddSingleton(NpgsqlDataSource.Create(builder.Configuration.GetConnectionString("Lancamentos")!));
builder.Services.AddSingleton(TimeProvider.System);
builder.Services.AddSingleton<IRepositorioLancamentos, RepositorioLancamentos>();
builder.Services.AddSingleton<IEnvioDeEventos, EnvioRabbitMq>();
builder.Services.AddSingleton<ServicoLancamentos>();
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

lancamentos.MapPost("/", async (NovoLancamento comando, ClaimsPrincipal usuario, ServicoLancamentos servico) =>
    Responder(await servico.RegistrarAsync(usuario.ComercianteId(), comando)));

lancamentos.MapPost("/{id:guid}/estorno", async (Guid id, ClaimsPrincipal usuario, ServicoLancamentos servico) =>
    Responder(await servico.EstornarAsync(usuario.ComercianteId(), id)));

lancamentos.MapGet("/{id:guid}", async (Guid id, ClaimsPrincipal usuario, ServicoLancamentos servico) =>
    await servico.ObterAsync(usuario.ComercianteId(), id) is { } l ? Results.Ok(LancamentoResposta.De(l)) : Results.NotFound());

lancamentos.MapGet("/", async (DateOnly data, ClaimsPrincipal usuario, ServicoLancamentos servico) =>
    Results.Ok((await servico.ListarDoDiaAsync(usuario.ComercianteId(), data)).Select(LancamentoResposta.De)));

app.Run();

// Traduz o resultado do caso de uso para HTTP.
static IResult Responder(ResultadoOperacao r) => r.Status switch
{
    StatusOperacao.Ok => Results.Created($"/lancamentos/{r.Lancamento!.Id}", LancamentoResposta.De(r.Lancamento)),
    StatusOperacao.Invalido => Results.ValidationProblem(new Dictionary<string, string[]> { ["lancamento"] = r.Erros.ToArray() }),
    StatusOperacao.NaoEncontrado => Results.NotFound(),
    StatusOperacao.Conflito => Results.Conflict(new { erros = r.Erros }),
    _ => Results.StatusCode(StatusCodes.Status500InternalServerError)
};

public sealed record TokenDevRequest(string ComercianteId);

public sealed record LancamentoResposta(
    Guid Id, TipoLancamento Tipo, decimal Valor, DateOnly DataCompetencia, string? Descricao, DateTime CriadoEm, Guid? EstornoDe)
{
    public static LancamentoResposta De(Lancamento l) =>
        new(l.Id, l.Tipo, l.Valor.Montante, l.DataCompetencia, l.Descricao, l.CriadoEmUtc, l.EstornoDe);
}
