using FluxoCaixa.Comum;

namespace FluxoCaixa.Consolidado.Worker.Dominio;

/// <summary>Regra de consolidação: saldo do dia = Σ créditos − Σ débitos.</summary>
public static class CalculoSaldo
{
    /// <summary>Quanto um lançamento soma em créditos e em débitos.</summary>
    public static (decimal Creditos, decimal Debitos) Parcelas(TipoLancamento tipo, decimal valor) => tipo switch
    {
        TipoLancamento.Credito => (valor, 0m),
        TipoLancamento.Debito => (0m, valor),
        _ => throw new ArgumentOutOfRangeException(nameof(tipo), tipo, "Tipo de lançamento desconhecido.")
    };

    /// <summary>Saldo de um conjunto de eventos do mesmo dia (usado em testes e em reprocessamento).</summary>
    public static decimal SaldoDoDia(IEnumerable<LancamentoRegistrado> eventos) =>
        eventos.DistinctBy(e => e.EventId)
               .Select(e => Parcelas(e.Tipo, e.Valor))
               .Sum(p => p.Creditos - p.Debitos);
}
