using System.Text;
using FluxoCaixa.Comum;
using RabbitMQ.Client;

namespace FluxoCaixa.Lancamentos.Api.Mensageria;

/// <summary>Um evento do outbox pronto para envio: o id (para rastreio e idempotência), o tipo (define a rota) e o JSON.</summary>
public sealed record EventoPendente(Guid EventId, string TipoEvento, string Payload);

/// <summary>
/// Porta de saída para a mensageria (DIP). Trocar RabbitMQ por Pub/Sub = nova implementação desta interface.
/// Enviar só retorna depois que o broker confirmou ter guardado todos os eventos; senão lança exceção.
/// </summary>
public interface IEnvioDeEventos
{
    void Enviar(IReadOnlyList<EventoPendente> eventos);
}

/// <summary>
/// Envio ao RabbitMQ com publisher confirms. Mantém uma conexão aberta entre os lotes e a recria
/// depois de qualquer falha; usada por um único publicador por instância, por isso sem concorrência.
/// </summary>
public sealed class EnvioRabbitMq(IConfiguration configuracao) : IEnvioDeEventos, IDisposable
{
    private IConnection? _conexao;
    private IModel? _canal;

    public void Enviar(IReadOnlyList<EventoPendente> eventos)
    {
        try
        {
            var canal = Canal();
            foreach (var evento in eventos)
            {
                var propriedades = canal.CreateBasicProperties();
                propriedades.Persistent = true;                 // sobrevive a reinício do broker
                propriedades.MessageId = evento.EventId.ToString();
                propriedades.Type = evento.TipoEvento;           // o consumidor escolhe o tratamento por aqui
                propriedades.ContentType = "application/json";
                canal.BasicPublish(Topologia.Exchange, Topologia.ChaveDoEvento(evento.TipoEvento), propriedades,
                    Encoding.UTF8.GetBytes(evento.Payload));
            }
            canal.WaitForConfirmsOrDie(TimeSpan.FromSeconds(10)); // o broker confirmou que guardou
        }
        catch
        {
            Fechar(); // a próxima tentativa abre conexão nova
            throw;
        }
    }

    private IModel Canal()
    {
        if (_canal is { IsOpen: true }) return _canal;
        Fechar();
        _conexao = Topologia.Conectar(configuracao["RabbitMq:Uri"]!, "lancamentos-api");
        _canal = _conexao.CreateModel();
        _canal.ConfirmSelect();
        Topologia.Declarar(_canal);
        return _canal;
    }

    private void Fechar()
    {
        try { _canal?.Dispose(); _conexao?.Dispose(); } catch { /* já caiu */ }
        _canal = null;
        _conexao = null;
    }

    public void Dispose() => Fechar();
}
