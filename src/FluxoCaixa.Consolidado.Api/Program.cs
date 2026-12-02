using Dapper;
using FluxoCaixa.Comum;
using Microsoft.Extensions.Caching.Memory;
using Microsoft.OpenApi.Models;
using Npgsql;
using System.Security.Claims;

var builder = WebApplication.CreateBuilder(args);

builder.Logging.ClearProviders();
builder.Logging.AddJsonConsole();

builder.Services.AddSingleton(NpgsqlDataSource.Create(builder.Configuration.GetConnectionString("Consolidado")!));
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

// Leitura O(1) de um saldo já calculado + cache curto (ADR-0004).
var duracaoCache = TimeSpan.FromSeconds(builder.Configuration.GetValue("Cache:Segundos", 5));

app.MapGet("/consolidado/{data}", async (DateOnly data, ClaimsPrincipal usuario, IMemoryCache cache, NpgsqlDataSource ds) =>
{
    var comercianteId = usuario.ComercianteId();
    var saldo = await cache.GetOrCreateAsync($"{comercianteId}:{data:yyyy-MM-dd}", async entrada =>
    {
        entrada.AbsoluteExpirationRelativeToNow = duracaoCache;
        await using var con = await ds.OpenConnectionAsync();
        var linha = await con.QuerySingleOrDefaultAsync<SaldoLinha>("""
            SELECT total_creditos AS TotalCreditos, total_debitos AS TotalDebitos,
                   quantidade_lancamentos AS QuantidadeLancamentos, atualizado_em AS AtualizadoEm
            FROM saldo_diario
            WHERE comerciante_id = @comercianteId AND data = @data::date
            """, new { comercianteId, data = data.ToDateTime(TimeOnly.MinValue) });
        linha ??= new SaldoLinha();
        return new SaldoDiarioResposta(data, linha.TotalCreditos, linha.TotalDebitos,
            linha.TotalCreditos - linha.TotalDebitos, linha.QuantidadeLancamentos, linha.AtualizadoEm);
    });
    return Results.Ok(saldo);
}).RequireAuthorization();

app.Run();

public sealed class SaldoLinha
{
    public decimal TotalCreditos { get; set; }
    public decimal TotalDebitos { get; set; }
    public int QuantidadeLancamentos { get; set; }
    public DateTime? AtualizadoEm { get; set; }
}

public sealed record SaldoDiarioResposta(
    DateOnly Data, decimal TotalCreditos, decimal TotalDebitos, decimal Saldo,
    int QuantidadeLancamentos, DateTime? AtualizadoEm);
