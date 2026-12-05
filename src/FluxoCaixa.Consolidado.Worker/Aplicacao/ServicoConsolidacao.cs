using FluxoCaixa.Comum;
using FluxoCaixa.Consolidado.Worker.Dominio;

namespace FluxoCaixa.Consolidado.Worker.Aplicacao;

/// <summary>
/// Serviço de aplicação da consolidação: recebe os eventos, usa a regra de domínio (CalculoSaldo)
/// e pede ao repositório para gravar de forma idempotente. Não conhece SQL nem a fila.
/// </summary>
public sealed class ServicoConsolidacao(IRepositorioSaldos repositorio)
{
    /// <returns>true se aplicou; false se o evento já tinha sido processado (reentrega).</returns>
    public bool Aplicar(LancamentoRegistrado evento) =>
        repositorio.AplicarSeNovo(evento, CalculoSaldo.Parcelas(evento.Tipo, evento.Valor));

    /// <summary>Reconstrói o saldo do dia pedido (ADR-0008) e devolve os totais recalculados.</summary>
    public TotaisDoDia Reconstruir(ReprocessamentoSolicitado pedido) =>
        repositorio.ReconstruirDia(pedido.ComercianteId, pedido.Data);
}
