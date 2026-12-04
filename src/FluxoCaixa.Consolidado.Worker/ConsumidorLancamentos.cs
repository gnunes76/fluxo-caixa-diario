using System.Text;
using System.Text.Json;
using FluxoCaixa.Comum;
using FluxoCaixa.Consolidado.Worker.Aplicacao;
using System.Data.Common;
using RabbitMQ.Client;
using RabbitMQ.Client.Events;

namespace FluxoCaixa.Consolidado.Worker;

/// <summary>
/// Consome LancamentoRegistrado. Confirma (ack) só depois de gravar no banco.
/// - Mensagem inválida  → fila de mensagens mortas (DLQ), sem travar as demais.
/// - Banco indisponível → devolve para a fila e espera; nada se perde.
/// Várias instâncias podem consumir a mesma fila (a idempotência protege o saldo).
/// </summary>
public sealed class ConsumidorLancamentos(ServicoConsolidacao consolidacao, IConfiguration cfg, ILogger<ConsumidorLancamentos> log)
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
                _conexao = Topologia.Conectar(cfg["RabbitMq:Uri"]!, "consolidador");
                _canal = _conexao.CreateModel();
                Topologia.Declarar(_canal);
                _canal.BasicQos(prefetchSize: 0, prefetchCount: 20, global: false);
            }
            catch (Exception ex)
            {
                log.LogWarning(ex, "Fila indisponível; nova tentativa em 5s");
                await Task.Delay(TimeSpan.FromSeconds(5), parar);
            }
        }
        if (_canal is null) return;

        var consumidor = new EventingBasicConsumer(_canal);
        consumidor.Received += (_, msg) => Processar(_canal, msg);
        _canal.BasicConsume(Topologia.FilaConsolidado, autoAck: false, consumer: consumidor);
        log.LogInformation("Consumindo a fila {Fila}", Topologia.FilaConsolidado);

        await Task.Delay(Timeout.Infinite, parar);
    }

    private void Processar(IModel canal, BasicDeliverEventArgs msg)
    {
        LancamentoRegistrado? evento;
        try
        {
            evento = LancamentoRegistrado.DeJson(Encoding.UTF8.GetString(msg.Body.Span));
            if (evento is null) throw new JsonException("Mensagem vazia.");
        }
        catch (JsonException ex)
        {
            log.LogError(ex, "Mensagem inválida {MessageId} enviada para a DLQ", msg.BasicProperties.MessageId);
            canal.BasicNack(msg.DeliveryTag, multiple: false, requeue: false);
            return;
        }

        try
        {
            var aplicado = consolidacao.Aplicar(evento);
            canal.BasicAck(msg.DeliveryTag, multiple: false);
            log.LogInformation("Evento {EventId} do lançamento {LancamentoId}: {Resultado}",
                evento.EventId, evento.LancamentoId, aplicado ? "aplicado" : "ignorado (já processado)");
        }
        catch (DbException ex) // qualquer banco: indisponibilidade é transitória
        {
            log.LogWarning(ex, "Banco indisponível; evento {EventId} volta para a fila", evento.EventId);
            Thread.Sleep(TimeSpan.FromSeconds(2)); // espera simples antes de receber de novo
            canal.BasicNack(msg.DeliveryTag, multiple: false, requeue: true);
        }
        catch (Exception ex)
        {
            log.LogError(ex, "Erro inesperado no evento {EventId}; enviado para a DLQ", evento.EventId);
            canal.BasicNack(msg.DeliveryTag, multiple: false, requeue: false);
        }
    }

    public override void Dispose()
    {
        try { _canal?.Dispose(); _conexao?.Dispose(); } catch { /* encerrando */ }
        base.Dispose();
    }
}
