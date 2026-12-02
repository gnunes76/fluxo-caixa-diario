using System.Text;
using Dapper;
using FluxoCaixa.Comum;
using Npgsql;
using RabbitMQ.Client;

namespace FluxoCaixa.Lancamentos.Api.Mensageria;

public sealed class Pendente
{
    public long Id { get; set; }
    public Guid EventId { get; set; }
    public string Payload { get; set; } = "";
}

/// <summary>
/// Lê o outbox e publica na fila. Roda dentro de cada instância da API:
/// FOR UPDATE SKIP LOCKED garante que duas instâncias não peguem a mesma linha.
/// Se a fila estiver fora, a API continua aceitando lançamentos; aqui só se tenta de novo.
/// </summary>
public sealed class PublicadorOutbox(NpgsqlDataSource dataSource, IConfiguration cfg, ILogger<PublicadorOutbox> log)
    : BackgroundService
{
    private const int Lote = 100;
    private IConnection? _conexao;
    private IModel? _canal;

    protected override async Task ExecuteAsync(CancellationToken parar)
    {
        var espera = TimeSpan.FromSeconds(1);
        while (!parar.IsCancellationRequested)
        {
            try
            {
                var publicados = await PublicarLoteAsync();
                espera = TimeSpan.FromSeconds(1);
                if (publicados < Lote) await Task.Delay(TimeSpan.FromMilliseconds(500), parar);
            }
            catch (OperationCanceledException) when (parar.IsCancellationRequested) { }
            catch (Exception ex)
            {
                log.LogWarning(ex, "Falha ao publicar o outbox; nova tentativa em {Espera}s", espera.TotalSeconds);
                FecharCanal();
                await Task.Delay(espera, parar);
                espera = TimeSpan.FromSeconds(Math.Min(espera.TotalSeconds * 2, 30)); // espera crescente
            }
        }
    }

    private async Task<int> PublicarLoteAsync()
    {
        await using var con = await dataSource.OpenConnectionAsync();
        await using var tx = await con.BeginTransactionAsync();

        var pendentes = (await con.QueryAsync<Pendente>("""
            SELECT id AS Id, event_id AS EventId, payload::text AS Payload
            FROM outbox
            WHERE publicado_em IS NULL
            ORDER BY id
            LIMIT @Lote
            FOR UPDATE SKIP LOCKED
            """, new { Lote }, tx)).ToList();

        if (pendentes.Count == 0)
        {
            await tx.CommitAsync();
            return 0;
        }

        var canal = Canal();
        foreach (var p in pendentes)
        {
            var props = canal.CreateBasicProperties();
            props.Persistent = true;                 // sobrevive a reinício do broker
            props.MessageId = p.EventId.ToString();
            props.Type = LancamentoRegistrado.Nome;
            props.ContentType = "application/json";
            canal.BasicPublish(Topologia.Exchange, Topologia.ChaveLancamentoRegistrado, props, Encoding.UTF8.GetBytes(p.Payload));
        }
        canal.WaitForConfirmsOrDie(TimeSpan.FromSeconds(10)); // o broker confirmou que guardou

        await con.ExecuteAsync("UPDATE outbox SET publicado_em = now() WHERE id = @Id",
            pendentes.Select(p => new { p.Id }), tx);
        await tx.CommitAsync();

        log.LogInformation("Outbox: {Quantidade} evento(s) publicado(s)", pendentes.Count);
        return pendentes.Count;
    }

    private IModel Canal()
    {
        if (_canal is { IsOpen: true }) return _canal;
        FecharCanal();
        _conexao = Topologia.Conectar(cfg["RabbitMq:Uri"]!, "lancamentos-api");
        _canal = _conexao.CreateModel();
        _canal.ConfirmSelect();
        Topologia.Declarar(_canal);
        return _canal;
    }

    private void FecharCanal()
    {
        try { _canal?.Dispose(); _conexao?.Dispose(); } catch { /* já caiu */ }
        _canal = null;
        _conexao = null;
    }

    public override void Dispose()
    {
        FecharCanal();
        base.Dispose();
    }
}
