using System.Text;
using FluxoCaixa.Comum;
using RabbitMQ.Client;

namespace FluxoCaixa.Lancamentos.Api.Mensageria;

public sealed record EventoPendente(Guid EventId, string Payload);

/// <summary>
/// Porta de saída para a mensageria (DIP). Trocar RabbitMQ por Pub/Sub = nova implementação desta interface.
/// Enviar só retorna depois que o broker confirmou ter guardado todos os eventos; senão lança exceção.
/// </summary>
public interface IEnvioDeEventos
{
    void Enviar(IReadOnlyList<EventoPendente> eventos);
}

public sealed class EnvioRabbitMq(IConfiguration cfg) : IEnvioDeEventos, IDisposable
{
    private IConnection? _conexao;
    private IModel? _canal;

    public void Enviar(IReadOnlyList<EventoPendente> eventos)
    {
        try
        {
            var canal = Canal();
            foreach (var e in eventos)
            {
                var props = canal.CreateBasicProperties();
                props.Persistent = true;                 // sobrevive a reinício do broker
                props.MessageId = e.EventId.ToString();
                props.Type = LancamentoRegistrado.Nome;
                props.ContentType = "application/json";
                canal.BasicPublish(Topologia.Exchange, Topologia.ChaveLancamentoRegistrado, props, Encoding.UTF8.GetBytes(e.Payload));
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
        _conexao = Topologia.Conectar(cfg["RabbitMq:Uri"]!, "lancamentos-api");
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
