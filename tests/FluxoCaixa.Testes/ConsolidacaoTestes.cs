using FluxoCaixa.Comum;
using FluxoCaixa.Consolidado.Worker.Dominio;

namespace FluxoCaixa.Testes;

/// <summary>Regra de consolidação (domínio) e contratos dos eventos que trafegam na fila.</summary>
public class ConsolidacaoTestes
{
    private static readonly DateOnly Dia = new(2026, 12, 2);

    [Fact]
    public void Credito_soma_em_creditos_e_debito_em_debitos()
    {
        Assert.Equal(new Parcelas(100m, 0m), CalculoSaldo.Parcelas(TipoLancamento.Credito, 100m));
        Assert.Equal(new Parcelas(0m, 30m), CalculoSaldo.Parcelas(TipoLancamento.Debito, 30m));
    }

    [Fact]
    public void Totais_do_dia_somam_creditos_e_debitos_e_contam_os_lancamentos()
    {
        var totais = CalculoSaldo.Totais(new[]
        {
            (TipoLancamento.Credito, 100m),
            (TipoLancamento.Credito, 50.50m),
            (TipoLancamento.Debito, 30m)
        });

        Assert.Equal(new TotaisDoDia(150.50m, 30m, 3), totais);
        Assert.Equal(120.50m, totais.Saldo);
    }

    [Fact]
    public void Lancamento_registrado_sobrevive_a_ida_e_volta_em_json_com_tipo_por_extenso()
    {
        var original = new LancamentoRegistrado(Guid.NewGuid(), Guid.NewGuid(), "comerciante-1", TipoLancamento.Debito, 12.34m, Dia, DateTime.UtcNow);
        var json = original.ParaJson();

        Assert.Contains("\"tipo\":\"Debito\"", json);
        Assert.Contains("\"dataCompetencia\":\"2026-12-02\"", json);
        Assert.Equal(original, LancamentoRegistrado.DeJson(json));
    }

    [Fact]
    public void Pedido_de_reprocessamento_sobrevive_a_ida_e_volta_em_json()
    {
        var original = new ReprocessamentoSolicitado(Guid.NewGuid(), "comerciante-1", Dia, DateTime.UtcNow);

        Assert.Equal(original, ReprocessamentoSolicitado.DeJson(original.ParaJson()));
    }

    [Fact]
    public void Cada_tipo_de_evento_tem_a_sua_rota_na_fila()
    {
        Assert.Equal(Topologia.ChaveLancamentoRegistrado, Topologia.ChaveDoEvento(LancamentoRegistrado.Nome));
        Assert.Equal(Topologia.ChaveReprocessamentoSolicitado, Topologia.ChaveDoEvento(ReprocessamentoSolicitado.Nome));
        Assert.Throws<ArgumentOutOfRangeException>(() => Topologia.ChaveDoEvento("Desconhecido"));
    }
}
