using Dapper;
using Npgsql;

namespace FluxoCaixa.Lancamentos.Api.Mensageria;

/// <summary>Linha pendente do outbox como o Dapper a lê (só o que é preciso para enviar e depois marcar).</summary>
public sealed class LinhaOutbox
{
    public long Id { get; set; }
    public Guid EventId { get; set; }
    public string TipoEvento { get; set; } = "";
    public string Payload { get; set; } = "";
}

/// <summary>
/// Lê o outbox e entrega os eventos à mensageria (via IEnvioDeEventos). Roda dentro de cada instância da API:
/// FOR UPDATE SKIP LOCKED garante que duas instâncias não peguem a mesma linha.
/// Se a fila estiver fora, a API continua aceitando lançamentos; aqui só se tenta de novo.
/// </summary>
public sealed class PublicadorOutbox(NpgsqlDataSource dataSource, IEnvioDeEventos envio, ILogger<PublicadorOutbox> log)
    : BackgroundService
{
    private const int Lote = 100;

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
            catch (Exception erro)
            {
                log.LogWarning(erro, "Falha ao publicar o outbox; nova tentativa em {Espera}s", espera.TotalSeconds);
                await Task.Delay(espera, parar);
                espera = TimeSpan.FromSeconds(Math.Min(espera.TotalSeconds * 2, 30)); // espera crescente
            }
        }
    }

    private async Task<int> PublicarLoteAsync()
    {
        await using var conexao = await dataSource.OpenConnectionAsync();
        await using var transacao = await conexao.BeginTransactionAsync();

        var pendentes = (await conexao.QueryAsync<LinhaOutbox>("""
            SELECT id AS Id, event_id AS EventId, tipo_evento AS TipoEvento, payload::text AS Payload
            FROM outbox
            WHERE publicado_em IS NULL
            ORDER BY id
            LIMIT @Lote
            FOR UPDATE SKIP LOCKED
            """, new { Lote }, transacao)).ToList();

        if (pendentes.Count == 0)
        {
            await transacao.CommitAsync();
            return 0;
        }

        envio.Enviar(pendentes.Select(pendente => new EventoPendente(pendente.EventId, pendente.TipoEvento, pendente.Payload)).ToList());

        await conexao.ExecuteAsync("UPDATE outbox SET publicado_em = now() WHERE id = @Id",
            pendentes.Select(pendente => new { pendente.Id }), transacao);
        await transacao.CommitAsync();

        log.LogInformation("Outbox: {Quantidade} evento(s) publicado(s)", pendentes.Count);
        return pendentes.Count;
    }
}
