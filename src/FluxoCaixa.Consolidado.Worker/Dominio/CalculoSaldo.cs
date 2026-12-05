using FluxoCaixa.Comum;

namespace FluxoCaixa.Consolidado.Worker.Dominio;

/// <summary>Quanto um lançamento soma em créditos e em débitos do dia (um dos dois é sempre zero).</summary>
public readonly record struct Parcelas(decimal Creditos, decimal Debitos);

/// <summary>Totais de um dia de um comerciante: é o que o relatório de saldo diário mostra.</summary>
public readonly record struct TotaisDoDia(decimal Creditos, decimal Debitos, int Quantidade)
{
    public decimal Saldo => Creditos - Debitos;
}

/// <summary>
/// Regra de consolidação: saldo do dia = Σ créditos − Σ débitos.
/// Usada nos dois caminhos que mexem no saldo: aplicar um evento (Parcelas) e reconstruir o dia (Totais).
/// </summary>
public static class CalculoSaldo
{
    public static Parcelas Parcelas(TipoLancamento tipo, decimal valor) => tipo switch
    {
        TipoLancamento.Credito => new Parcelas(valor, 0m),
        TipoLancamento.Debito => new Parcelas(0m, valor),
        _ => throw new ArgumentOutOfRangeException(nameof(tipo), tipo, "Tipo de lançamento desconhecido.")
    };

    /// <summary>Totais do dia a partir de todos os lançamentos aplicados nele (reconstrução, ADR-0008).</summary>
    public static TotaisDoDia Totais(IEnumerable<(TipoLancamento Tipo, decimal Valor)> lancamentos)
    {
        var totais = new TotaisDoDia(0m, 0m, 0);
        foreach (var (tipo, valor) in lancamentos)
        {
            var parcelas = Parcelas(tipo, valor);
            totais = new TotaisDoDia(totais.Creditos + parcelas.Creditos, totais.Debitos + parcelas.Debitos, totais.Quantidade + 1);
        }
        return totais;
    }
}
