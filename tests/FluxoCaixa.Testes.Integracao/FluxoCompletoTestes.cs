using System.Text;
using Dapper;
using FluxoCaixa.Comum;
using FluxoCaixa.Consolidado.Worker;
using FluxoCaixa.Consolidado.Worker.Aplicacao;
using FluxoCaixa.Consolidado.Worker.Dados;
using FluxoCaixa.Consolidado.Worker.Dominio;
using FluxoCaixa.Lancamentos.Api.Aplicacao;
using FluxoCaixa.Lancamentos.Api.Dados;
using FluxoCaixa.Lancamentos.Api.Mensageria;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging.Abstractions;
using RabbitMQ.Client;

namespace FluxoCaixa.Testes.Integracao;

/// <summary>
/// O caminho inteiro com as classes reais: caso de uso → outbox → publicador → RabbitMQ → consumidor → saldo.
/// Prova as formas de reprocessamento e a idempotência: reentrega, DLQ devolvida à fila e reprocessamento do dia.
/// Com um único consumidor, a fila entrega em ordem; por isso, quando a última mensagem enviada aparece no saldo,
/// todas as anteriores (inclusive as repetidas) já foram tratadas.
/// </summary>
[Collection(ColecaoIntegracao.Nome)]
public sealed class FluxoCompletoTestes(AmbienteIntegracao ambiente)
{
    private static readonly DateOnly Ontem = DateOnly.FromDateTime(DateTime.UtcNow).AddDays(-1);
    private readonly string _comerciante = $"loja-{Guid.NewGuid():N}";

    /// <summary>Um serviço de segundo plano em execução no teste; ao final, para e libera a conexão com a fila.</summary>
    private sealed class EmExecucao(BackgroundService servico, params IDisposable[] recursos) : IAsyncDisposable
    {
        public async ValueTask DisposeAsync()
        {
            await servico.StopAsync(CancellationToken.None);
            servico.Dispose();
            foreach (var recurso in recursos) recurso.Dispose();
        }
    }

    private async Task<EmExecucao> IniciarPublicadorAsync()
    {
        var envio = new EnvioRabbitMq(ambiente.Configuracao());
        var publicador = new PublicadorOutbox(ambiente.BancoLancamentos, envio, NullLogger<PublicadorOutbox>.Instance);
        await publicador.StartAsync(CancellationToken.None);
        return new EmExecucao(publicador, envio);
    }

    private async Task<EmExecucao> IniciarConsumidorAsync()
    {
        var consumidor = new ConsumidorLancamentos(new ServicoConsolidacao(new RepositorioSaldos(ambiente.BancoConsolidado)),
            ambiente.Configuracao(), NullLogger<ConsumidorLancamentos>.Instance);
        await consumidor.StartAsync(CancellationToken.None);
        return new EmExecucao(consumidor);
    }

    private ServicoLancamentos Lancamentos() => new(new RepositorioLancamentos(ambiente.BancoLancamentos), TimeProvider.System);

    private async Task<Guid> LancarAsync(TipoLancamento tipo, decimal valor) =>
        (await Lancamentos().RegistrarAsync(_comerciante, new NovoLancamento(tipo, valor, Ontem, "teste"))).Lancamento!.Id;

    private async Task<TotaisDoDia> SaldoAsync()
    {
        await using var conexao = await ambiente.BancoConsolidado.OpenConnectionAsync();
        var linhas = await conexao.QueryAsync<(decimal Creditos, decimal Debitos, int Quantidade)>(
            "SELECT total_creditos, total_debitos, quantidade_lancamentos FROM saldo_diario WHERE comerciante_id = @_comerciante AND data = @dia::date",
            new { _comerciante, dia = Ontem.ToDateTime(TimeOnly.MinValue) });
        return linhas.Select(linha => new TotaisDoDia(linha.Creditos, linha.Debitos, linha.Quantidade)).SingleOrDefault(); // sem linha: tudo zero
    }

    private Task<TotaisDoDia> SaldoChegarAsync(TotaisDoDia esperado, string descricao) =>
        Esperar.AteQueAsync(SaldoAsync, saldo => saldo == esperado, descricao);

    private async Task ExecutarNoOutboxAsync(string sql)
    {
        await using var conexao = await ambiente.BancoLancamentos.OpenConnectionAsync();
        await conexao.ExecuteAsync(sql, new { _comerciante });
    }

    private static void Publicar(IModel canal, string exchange, string chave, string tipo, string json)
    {
        var propriedades = canal.CreateBasicProperties();
        propriedades.Persistent = true;
        propriedades.Type = tipo;
        canal.BasicPublish(exchange, chave, propriedades, Encoding.UTF8.GetBytes(json));
    }

    private LancamentoRegistrado Evento(TipoLancamento tipo, decimal valor) =>
        new(Guid.NewGuid(), Guid.NewGuid(), _comerciante, tipo, valor, Ontem, DateTime.UtcNow);

    [FatoComDocker]
    public async Task Lancamento_chega_ao_saldo_pela_fila_e_o_reenvio_dos_mesmos_eventos_nao_duplica()
    {
        await using var consumidor = await IniciarConsumidorAsync();
        await using var publicador = await IniciarPublicadorAsync();

        await LancarAsync(TipoLancamento.Credito, 100m);
        await LancarAsync(TipoLancamento.Debito, 30m);
        await SaldoChegarAsync(new TotaisDoDia(100m, 30m, 2), "os dois lançamentos chegarem ao saldo");

        // Reentrega: os mesmos eventos (mesmo eventId) saem de novo pela fila, como após uma falha antes do ack.
        await ExecutarNoOutboxAsync("UPDATE outbox SET publicado_em = NULL WHERE payload->>'comercianteId' = @_comerciante");
        await LancarAsync(TipoLancamento.Credito, 1m); // marcador: enviado depois das repetições

        await SaldoChegarAsync(new TotaisDoDia(101m, 30m, 3), "o marcador chegar sem as repetições somarem");
    }

    [FatoComDocker]
    public async Task Mensagem_invalida_vai_para_a_dlq_sem_travar_as_demais()
    {
        using var fila = ambiente.AbrirCanal();
        var canal = fila.Canal;
        canal.QueuePurge(Topologia.FilaMortas);
        await using var consumidor = await IniciarConsumidorAsync();

        Publicar(canal, Topologia.Exchange, Topologia.ChaveLancamentoRegistrado, LancamentoRegistrado.Nome, "isto não é JSON");
        Publicar(canal, Topologia.Exchange, Topologia.ChaveLancamentoRegistrado, LancamentoRegistrado.Nome,
            Evento(TipoLancamento.Credito, 50m).ParaJson());

        await SaldoChegarAsync(new TotaisDoDia(50m, 0m, 1), "a mensagem válida, enviada depois da inválida, ser aplicada");
        await Esperar.AteQueAsync(() => Task.FromResult(canal.MessageCount(Topologia.FilaMortas)), quantidade => quantidade == 1,
            "a mensagem inválida estar na DLQ");
    }

    [FatoComDocker]
    public async Task Mensagens_da_dlq_devolvidas_a_fila_sao_aplicadas_uma_unica_vez()
    {
        using var fila = ambiente.AbrirCanal();
        var canal = fila.Canal;
        var jaAplicado = Evento(TipoLancamento.Credito, 70m);
        var naoAplicado = Evento(TipoLancamento.Debito, 20m);
        await using var consumidor = await IniciarConsumidorAsync();
        Publicar(canal, Topologia.Exchange, Topologia.ChaveLancamentoRegistrado, LancamentoRegistrado.Nome, jaAplicado.ParaJson());
        await SaldoChegarAsync(new TotaisDoDia(70m, 0m, 1), "o primeiro evento ser aplicado");

        // Na DLQ: uma cópia do evento já aplicado e um evento que nunca foi aplicado.
        // "Devolver à fila" é o que o painel do RabbitMQ faz em Move messages: tirar da DLQ e publicar de novo.
        canal.QueuePurge(Topologia.FilaMortas);
        Publicar(canal, "", Topologia.FilaMortas, LancamentoRegistrado.Nome, jaAplicado.ParaJson());
        Publicar(canal, "", Topologia.FilaMortas, LancamentoRegistrado.Nome, naoAplicado.ParaJson());
        await Esperar.AteQueAsync(() => Task.FromResult(canal.MessageCount(Topologia.FilaMortas)), quantidade => quantidade == 2,
            "as duas mensagens estarem na DLQ");
        while (canal.BasicGet(Topologia.FilaMortas, autoAck: true) is { } mensagem)
            Publicar(canal, Topologia.Exchange, Topologia.ChaveLancamentoRegistrado, LancamentoRegistrado.Nome, Encoding.UTF8.GetString(mensagem.Body.Span));

        await SaldoChegarAsync(new TotaisDoDia(70m, 20m, 2), "o evento novo entrar e a cópia ser ignorada");
    }

    [FatoComDocker]
    public async Task Reprocessar_o_dia_recupera_evento_perdido_e_corrige_saldo_divergente()
    {
        await using var consumidor = await IniciarConsumidorAsync();
        var publicador = await IniciarPublicadorAsync();
        await LancarAsync(TipoLancamento.Credito, 100m);
        await LancarAsync(TipoLancamento.Debito, 40m);
        await SaldoChegarAsync(new TotaisDoDia(100m, 40m, 2), "os dois primeiros lançamentos chegarem ao saldo");

        // Falha simulada 1: um evento "perdido" (marcado como publicado sem nunca ter chegado à fila).
        await publicador.DisposeAsync();
        await LancarAsync(TipoLancamento.Credito, 25m);
        await ExecutarNoOutboxAsync("UPDATE outbox SET publicado_em = now() WHERE publicado_em IS NULL AND payload->>'comercianteId' = @_comerciante");
        // Falha simulada 2: saldo guardado divergente.
        await using (var conexao = await ambiente.BancoConsolidado.OpenConnectionAsync())
            await conexao.ExecuteAsync("UPDATE saldo_diario SET total_creditos = 999 WHERE comerciante_id = @_comerciante", new { _comerciante });

        await using var publicadorDeNovo = await IniciarPublicadorAsync();
        var resultado = await Lancamentos().SolicitarReprocessamentoAsync(_comerciante, Ontem);

        Assert.Equal(3, resultado.EventosReenviados);
        await SaldoChegarAsync(new TotaisDoDia(125m, 40m, 3), "o saldo do dia ser reconstruído com o evento recuperado");
    }
}
