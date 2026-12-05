using FluxoCaixa.Comum;
using FluxoCaixa.Consolidado.Api;
using Microsoft.Extensions.Caching.Memory;
using Microsoft.OpenApi;
using Npgsql;
using System.Security.Claims;

var builder = WebApplication.CreateBuilder(args);

builder.Logging.ClearProviders();
builder.Logging.AddJsonConsole();

builder.Services.AddSingleton(NpgsqlDataSource.Create(builder.Configuration.GetConnectionString("Consolidado")!));
builder.Services.AddSingleton<IConsultaSaldos, ConsultaSaldosPostgres>();
builder.Services.AddMemoryCache();
builder.Services.AddAutenticacaoFluxoCaixa(builder.Configuration);
builder.Services.AddHealthChecks();
builder.Services.AddEndpointsApiExplorer();
builder.Services.AddSwaggerGen(opcoes =>
{
    opcoes.SwaggerDoc("v1", new OpenApiInfo { Title = "API de Consolidado", Version = "v1" });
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
}

// Cache curto na frente da consulta (ADR-0004).
var duracaoCache = TimeSpan.FromSeconds(builder.Configuration.GetValue("Cache:Segundos", 5));

app.MapGet("/consolidado/{data}", async (DateOnly data, ClaimsPrincipal usuario, IMemoryCache cache, IConsultaSaldos consulta) =>
{
    var comercianteId = usuario.ComercianteId();
    var saldo = await cache.GetOrCreateAsync($"{comercianteId}:{data:yyyy-MM-dd}", entrada =>
    {
        entrada.AbsoluteExpirationRelativeToNow = duracaoCache;
        return consulta.ObterAsync(comercianteId, data);
    });
    return Results.Ok(saldo);
}).RequireAuthorization();

// Saldos de um período (até 31 dias): só os dias com movimento, em ordem de data. Mesmo cache curto.
app.MapGet("/consolidado", async (DateOnly inicio, DateOnly fim, ClaimsPrincipal usuario, IMemoryCache cache, IConsultaSaldos consulta) =>
{
    var erros = Periodo.Validar(inicio, fim);
    if (erros.Count > 0) return Results.ValidationProblem(new Dictionary<string, string[]> { ["periodo"] = erros.ToArray() });

    var comercianteId = usuario.ComercianteId();
    var saldos = await cache.GetOrCreateAsync($"{comercianteId}:{inicio:yyyy-MM-dd}:{fim:yyyy-MM-dd}", entrada =>
    {
        entrada.AbsoluteExpirationRelativeToNow = duracaoCache;
        return consulta.ListarPeriodoAsync(comercianteId, inicio, fim);
    });
    return Results.Ok(saldos);
}).RequireAuthorization();

app.Run();
