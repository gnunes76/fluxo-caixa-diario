using System.Text;
using System.Text.Json;
using FluxoCaixa.Comum;
using FluxoCaixa.Consolidado.Worker.Aplicacao;
using Npgsql;
using RabbitMQ.Client;
using RabbitMQ.Client.Events;

namespace FluxoCaixa.Consolidado.Worker;

/// <summary>
/// Consome a fila do consolidado (LancamentoRegistrado e ReprocessamentoSolicitado). Confirma (ack) só depois de gravar no banco.
/// - Mensagem inválida ou erro inesperado → fila de mensagens mortas (DLQ), sem travar as demais.
/// - Falha transitória do banco          → devolve para a fila e espera; nada se perde.
/// Várias instâncias podem consumir a mesma fila (a idempotência protege o saldo).
/// </summary>
public sealed class ConsumidorLancamentos(ServicoConsolidacao consolidacao, IConfiguration configuracao, ILogger<ConsumidorLancamentos> log)
    : BackgroundService
{
    private IConnection? _conexao;
    private IModel? _canal;

    protected override async Task ExecuteAsync(CancellationToken parar)
    {
        // Espera a fila ficar disponível (subida fora de ordem, reinício do broker).
        while (!parar.IsCancellationRequested && _canal is null)
        {
            try
            {
                _conexao = Topologia.Conectar(configuracao["RabbitMq:Uri"]!, "consolidador");
                _canal = _conexao.CreateModel();
                Topologia.Declarar(_canal);
                _canal.BasicQos(prefetchSize: 0, prefetchCount: 20, global: false);
            }
            catch (Exception erro)
            {
                log.LogWarning(erro, "Fila indisponível; nova tentativa em 5s");
                await Task.Delay(TimeSpan.FromSeconds(5), parar);
            }
        }
        if (_canal is null) return;

        var consumidor = new EventingBasicConsumer(_canal);
        consumidor.Received += (_, mensagem) => Processar(_canal, mensagem);
        _canal.BasicConsume(Topologia.FilaConsolidado, autoAck: false, consumer: consumidor);
        log.LogInformation("Consumindo a fila {Fila}", Topologia.FilaConsolidado);

        await Task.Delay(Timeout.Infinite, parar);
    }

    private void Processar(IModel canal, BasicDeliverEventArgs mensagem)
    {
        var idMensagem = mensagem.BasicProperties.MessageId;
        Func<string> tratar;
        try
        {
            tratar = Interpretar(mensagem);
        }
        catch (JsonException erro)
        {
            log.LogError(erro, "Mensagem inválida {MessageId} enviada para a DLQ", idMensagem);
            canal.BasicNack(mensagem.DeliveryTag, multiple: false, requeue: false);
            return;
        }

        try
        {
            var resultado = tratar();
            canal.BasicAck(mensagem.DeliveryTag, multiple: false);
            log.LogInformation("Mensagem {MessageId}: {Resultado}", idMensagem, resultado);
        }
        catch (NpgsqlException erro) when (erro.IsTransient) // banco fora, conexão caiu, deadlock: vale tentar de novo
        {
            log.LogWarning(erro, "Banco indisponível; mensagem {MessageId} volta para a fila", idMensagem);
            Thread.Sleep(TimeSpan.FromSeconds(2)); // espera simples antes de receber de novo
            canal.BasicNack(mensagem.DeliveryTag, multiple: false, requeue: true);
        }
        catch (Exception erro) // erro que não se resolve repetindo: devolver à fila travaria o processamento
        {
            log.LogError(erro, "Erro inesperado na mensagem {MessageId}; enviada para a DLQ", idMensagem);
            canal.BasicNack(mensagem.DeliveryTag, multiple: false, requeue: false);
        }
    }

    /// <summary>
    /// Lê a mensagem e devolve o tratamento a executar, conforme o tipo do evento.
    /// Mensagens sem tipo são tratadas como LancamentoRegistrado (o único tipo que existia antes do reprocessamento).
    /// </summary>
    private Func<string> Interpretar(BasicDeliverEventArgs mensagem)
    {
        var json = Encoding.UTF8.GetString(mensagem.Body.Span);

        if (mensagem.BasicProperties.Type == ReprocessamentoSolicitado.Nome)
        {
            var pedido = ReprocessamentoSolicitado.DeJson(json);
            if (pedido is null || string.IsNullOrWhiteSpace(pedido.ComercianteId)) throw new JsonException("Pedido de reprocessamento incompleto.");
            return () =>
            {
                var totais = consolidacao.Reconstruir(pedido);
                return $"saldo de {pedido.Data:yyyy-MM-dd} reconstruído com {totais.Quantidade} lançamento(s)";
            };
        }

        var evento = LancamentoRegistrado.DeJson(json);
        if (evento is null || evento.EventId == Guid.Empty || string.IsNullOrWhiteSpace(evento.ComercianteId))
            throw new JsonException("Evento de lançamento incompleto.");
        return () => consolidacao.Aplicar(evento)
            ? $"lançamento {evento.LancamentoId} aplicado"
            : $"lançamento {evento.LancamentoId} ignorado (já processado)";
    }

    public override void Dispose()
    {
        try { _canal?.Dispose(); _conexao?.Dispose(); } catch { /* encerrando */ }
        base.Dispose();
    }
}
