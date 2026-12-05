using FluxoCaixa.Comum;
using FluxoCaixa.Lancamentos.Api.Aplicacao;
using FluxoCaixa.Lancamentos.Api.Dados;
using FluxoCaixa.Lancamentos.Api.Dominio;
using FluxoCaixa.Lancamentos.Api.Mensageria;
using Microsoft.OpenApi;
using Npgsql;
using System.Security.Claims;

var builder = WebApplication.CreateBuilder(args);

builder.Logging.ClearProviders();
builder.Logging.AddJsonConsole(); // logs estruturados, coletados pela plataforma

// Composição: cada abstração ligada à sua implementação (o resto do código só conhece as interfaces).
var fuso = TimeZoneInfo.FindSystemTimeZoneById(builder.Configuration["FusoHorario"] ?? "America/Sao_Paulo");
builder.Services.AddSingleton(NpgsqlDataSource.Create(builder.Configuration.GetConnectionString("Lancamentos")!));
builder.Services.AddSingleton<TimeProvider>(new RelogioDoComerciante(fuso));
builder.Services.AddSingleton<IRepositorioLancamentos, RepositorioLancamentos>();
builder.Services.AddSingleton<IEnvioDeEventos, EnvioRabbitMq>();
builder.Services.AddSingleton<ServicoLancamentos>();
builder.Services.AddHostedService<PublicadorOutbox>();
builder.Services.AddAutenticacaoFluxoCaixa(builder.Configuration);
builder.Services.AddHealthChecks();
builder.Services.AddEndpointsApiExplorer();
builder.Services.AddSwaggerGen(opcoes =>
{
    opcoes.SwaggerDoc("v1", new OpenApiInfo { Title = "API de Lançamentos", Version = "v1" });
    opcoes.AddSecurityDefinition("Bearer", new OpenApiSecurityScheme { Type = SecuritySchemeType.Http, Scheme = "bearer", BearerFormat = "JWT" });
    opcoes.AddSecurityRequirement(documento => new OpenApiSecurityRequirement { [new OpenApiSecuritySchemeReference("Bearer", documento)] = [] });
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
    app.MapPost("/dev/token", (PedidoTokenDev pedido, IConfiguration configuracao) =>
        Results.Ok(new { token = Autenticacao.GerarTokenDev(configuracao, pedido.ComercianteId) }));
}

var lancamentos = app.MapGroup("/lancamentos").RequireAuthorization();

lancamentos.MapPost("/", async (NovoLancamento comando, ClaimsPrincipal usuario, ServicoLancamentos servico) =>
    Responder(await servico.RegistrarAsync(usuario.ComercianteId(), comando)));

lancamentos.MapPost("/{id:guid}/estorno", async (Guid id, ClaimsPrincipal usuario, ServicoLancamentos servico) =>
    Responder(await servico.EstornarAsync(usuario.ComercianteId(), id)));

// Reprocessar o dia (ADR-0008): 202 porque o efeito no saldo acontece depois, na Consolidação.
lancamentos.MapPost("/reprocessamento", async (DateOnly data, ClaimsPrincipal usuario, ServicoLancamentos servico) =>
{
    var resultado = await servico.SolicitarReprocessamentoAsync(usuario.ComercianteId(), data);
    return resultado.Aceito
        ? Results.Accepted(value: new { data, resultado.EventosReenviados })
        : Results.ValidationProblem(new Dictionary<string, string[]> { ["data"] = resultado.Erros.ToArray() });
});

lancamentos.MapGet("/{id:guid}", async (Guid id, ClaimsPrincipal usuario, ServicoLancamentos servico) =>
    await servico.ObterAsync(usuario.ComercianteId(), id) is { } lancamento
        ? Results.Ok(LancamentoResposta.De(lancamento))
        : Results.NotFound());

lancamentos.MapGet("/", async (DateOnly data, ClaimsPrincipal usuario, ServicoLancamentos servico) =>
    Results.Ok((await servico.ListarDoDiaAsync(usuario.ComercianteId(), data)).Select(LancamentoResposta.De)));

app.Run();

// Traduz o resultado do caso de uso para HTTP.
static IResult Responder(ResultadoOperacao resultado) => resultado.Status switch
{
    StatusOperacao.Ok => Results.Created($"/lancamentos/{resultado.Lancamento!.Id}", LancamentoResposta.De(resultado.Lancamento)),
    StatusOperacao.Invalido => Results.ValidationProblem(new Dictionary<string, string[]> { ["lancamento"] = resultado.Erros.ToArray() }),
    StatusOperacao.NaoEncontrado => Results.NotFound(),
    StatusOperacao.Conflito => Results.Conflict(new { erros = resultado.Erros }),
    _ => Results.StatusCode(StatusCodes.Status500InternalServerError)
};

/// <summary>Corpo do POST /dev/token (só em Development).</summary>
public sealed record PedidoTokenDev(string ComercianteId);

/// <summary>
/// Formato de saída de um lançamento na API. Separado da entidade para que mudanças internas do domínio
/// não alterem o contrato HTTP (e para não expor o comercianteId, que já vem do token).
/// </summary>
public sealed record LancamentoResposta(
    Guid Id, TipoLancamento Tipo, decimal Valor, DateOnly DataCompetencia, string? Descricao, DateTime CriadoEm, Guid? EstornoDe)
{
    public static LancamentoResposta De(Lancamento lancamento) =>
        new(lancamento.Id, lancamento.Tipo, lancamento.Valor.Montante, lancamento.DataCompetencia,
            lancamento.Descricao, lancamento.CriadoEmUtc, lancamento.EstornoDe);
}
