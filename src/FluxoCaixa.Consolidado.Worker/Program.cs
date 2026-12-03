using FluxoCaixa.Consolidado.Worker;
using Npgsql;

var builder = Host.CreateApplicationBuilder(args);

builder.Logging.ClearProviders();
builder.Logging.AddJsonConsole();

builder.Services.AddSingleton(NpgsqlDataSource.Create(builder.Configuration.GetConnectionString("Consolidado")!));
builder.Services.AddSingleton<IAplicadorDeEventos, AplicadorDeEventos>();
builder.Services.AddHostedService<ConsumidorLancamentos>();

builder.Build().Run();
