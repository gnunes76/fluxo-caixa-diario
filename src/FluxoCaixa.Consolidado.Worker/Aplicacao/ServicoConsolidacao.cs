using FluxoCaixa.Comum;
using FluxoCaixa.Consolidado.Worker.Dados;
using FluxoCaixa.Consolidado.Worker.Dominio;

namespace FluxoCaixa.Consolidado.Worker.Aplicacao;

/// <summary>
/// Serviço de aplicação da consolidação: recebe o evento, usa a regra de domínio (CalculoSaldo)
/// e pede ao repositório para aplicar de forma idempotente. Não conhece SQL nem a fila.
/// </summary>
public sealed class ServicoConsolidacao(IRepositorioSaldos repositorio)
{
    /// <returns>true se aplicou; false se o evento já tinha sido processado (reentrega).</returns>
    public bool Aplicar(LancamentoRegistrado evento)
    {
        var (creditos, debitos) = CalculoSaldo.Parcelas(evento.Tipo, evento.Valor);
        return repositorio.AplicarSeNovo(evento.EventId, evento.ComercianteId, evento.DataCompetencia, creditos, debitos);
    }
}
