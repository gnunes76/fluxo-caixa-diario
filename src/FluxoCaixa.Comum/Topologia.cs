using RabbitMQ.Client;

namespace FluxoCaixa.Comum;

/// <summary>
/// Declara exchange, fila e fila de mensagens mortas (DLQ). As declarações são idempotentes
/// e feitas pelo publicador e pelo consumidor: nenhum evento se perde por ordem de subida.
/// </summary>
public static class Topologia
{
    public const string Exchange = "fluxo-caixa";
    public const string ExchangeMortas = "fluxo-caixa.dlx";
    public const string FilaConsolidado = "consolidado.lancamentos";
    public const string FilaMortas = "consolidado.lancamentos.dlq";
    public const string ChaveLancamentoRegistrado = "lancamento.registrado";

    public static void Declarar(IModel canal)
    {
        canal.ExchangeDeclare(Exchange, ExchangeType.Topic, durable: true);
        canal.ExchangeDeclare(ExchangeMortas, ExchangeType.Fanout, durable: true);

        canal.QueueDeclare(FilaMortas, durable: true, exclusive: false, autoDelete: false);
        canal.QueueBind(FilaMortas, ExchangeMortas, routingKey: "");

        canal.QueueDeclare(FilaConsolidado, durable: true, exclusive: false, autoDelete: false,
            arguments: new Dictionary<string, object> { ["x-dead-letter-exchange"] = ExchangeMortas });
        canal.QueueBind(FilaConsolidado, Exchange, ChaveLancamentoRegistrado);
    }

    public static IConnection Conectar(string uri, string nomeCliente) =>
        new ConnectionFactory { Uri = new Uri(uri), AutomaticRecoveryEnabled = true }
            .CreateConnection(nomeCliente);
}
