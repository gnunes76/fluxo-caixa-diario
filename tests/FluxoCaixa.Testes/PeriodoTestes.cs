using FluxoCaixa.Consolidado.Api;

namespace FluxoCaixa.Testes;

/// <summary>Regra da consulta de saldos por período: fim não anterior ao início e no máximo 31 dias.</summary>
public class PeriodoTestes
{
    private static readonly DateOnly Inicio = new(2026, 12, 1);

    [Fact]
    public void Periodo_de_um_dia_e_de_31_dias_sao_aceitos()
    {
        Assert.Empty(Periodo.Validar(Inicio, Inicio));
        Assert.Empty(Periodo.Validar(Inicio, Inicio.AddDays(30)));
    }

    [Fact]
    public void Periodo_acima_de_31_dias_e_recusado()
    {
        Assert.Contains(Periodo.Validar(Inicio, Inicio.AddDays(31)), erro => erro.Contains("31 dias"));
    }

    [Fact]
    public void Fim_antes_do_inicio_e_recusado()
    {
        Assert.Contains(Periodo.Validar(Inicio, Inicio.AddDays(-1)), erro => erro.Contains("anterior"));
    }
}
