using FluxoCaixa.Consolidado.Worker;
using FluxoCaixa.Consolidado.Worker.Aplicacao;
using FluxoCaixa.Consolidado.Worker.Dados;
using FluxoCaixa.Consolidado.Worker.Dominio;
using Npgsql;

var builder = Host.CreateApplicationBuilder(args);

builder.Logging.ClearProviders();
builder.Logging.AddJsonConsole();

// Composição: a porta do domínio (IRepositorioSaldos) ligada à implementação em PostgreSQL.
builder.Services.AddSingleton(NpgsqlDataSource.Create(builder.Configuration.GetConnectionString("Consolidado")!));
builder.Services.AddSingleton<IRepositorioSaldos, RepositorioSaldos>();
builder.Services.AddSingleton<ServicoConsolidacao>();
builder.Services.AddHostedService<ConsumidorLancamentos>();

builder.Build().Run();
