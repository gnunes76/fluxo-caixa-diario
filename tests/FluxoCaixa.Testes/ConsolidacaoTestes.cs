using FluxoCaixa.Comum;
using FluxoCaixa.Consolidado.Worker.Dominio;

namespace FluxoCaixa.Testes;

public class ConsolidacaoTestes
{
    private static readonly DateOnly Dia = new(2026, 12, 2);

    private static LancamentoRegistrado Evento(TipoLancamento tipo, decimal valor, Guid? eventId = null) =>
        new(eventId ?? Guid.NewGuid(), Guid.NewGuid(), "comerciante-1", tipo, valor, Dia, DateTime.UtcNow);

    [Fact]
    public void Credito_soma_em_creditos_e_debito_em_debitos()
    {
        Assert.Equal((100m, 0m), CalculoSaldo.Parcelas(TipoLancamento.Credito, 100m));
        Assert.Equal((0m, 30m), CalculoSaldo.Parcelas(TipoLancamento.Debito, 30m));
    }

    [Fact]
    public void Saldo_do_dia_e_creditos_menos_debitos()
    {
        var eventos = new[]
        {
            Evento(TipoLancamento.Credito, 100m),
            Evento(TipoLancamento.Credito, 50.50m),
            Evento(TipoLancamento.Debito, 30m)
        };

        Assert.Equal(120.50m, CalculoSaldo.SaldoDoDia(eventos));
    }

    [Fact]
    public void Evento_reentregue_nao_e_contado_duas_vezes()
    {
        var id = Guid.NewGuid();
        var credito = Evento(TipoLancamento.Credito, 100m, id);

        Assert.Equal(100m, CalculoSaldo.SaldoDoDia(new[] { credito, credito with { } }));
    }

    [Fact]
    public void Evento_sobrevive_a_ida_e_volta_em_json_com_tipo_por_extenso()
    {
        var original = Evento(TipoLancamento.Debito, 12.34m);
        var json = original.ParaJson();

        Assert.Contains("\"tipo\":\"Debito\"", json);
        Assert.Contains("\"dataCompetencia\":\"2026-12-02\"", json);
        Assert.Equal(original, LancamentoRegistrado.DeJson(json));
    }
}
