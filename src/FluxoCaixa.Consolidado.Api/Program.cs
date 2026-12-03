using FluxoCaixa.Comum;
using FluxoCaixa.Consolidado.Api;
using Microsoft.Extensions.Caching.Memory;
using Microsoft.OpenApi.Models;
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
builder.Services.AddSwaggerGen(c =>
{
    c.SwaggerDoc("v1", new OpenApiInfo { Title = "API de Consolidado", Version = "v1" });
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

app.Run();
