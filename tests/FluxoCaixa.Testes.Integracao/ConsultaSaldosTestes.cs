using FluxoCaixa.Comum;
using FluxoCaixa.Consolidado.Api;
using FluxoCaixa.Consolidado.Worker.Dados;
using FluxoCaixa.Consolidado.Worker.Dominio;

namespace FluxoCaixa.Testes.Integracao;

/// <summary>A leitura da API de Consolidado contra um PostgreSQL real: um dia e um período.</summary>
[Collection(ColecaoIntegracao.Nome)]
public sealed class ConsultaSaldosTestes(AmbienteIntegracao ambiente)
{
    private static readonly DateOnly Dia1 = new(2026, 11, 10);
    private readonly string _comerciante = $"loja-{Guid.NewGuid():N}";

    private void Aplicar(string comerciante, DateOnly data, TipoLancamento tipo, decimal valor)
    {
        var evento = new LancamentoRegistrado(Guid.NewGuid(), Guid.NewGuid(), comerciante, tipo, valor, data, DateTime.UtcNow);
        new RepositorioSaldos(ambiente.BancoConsolidado).AplicarSeNovo(evento, CalculoSaldo.Parcelas(tipo, valor));
    }

    [FatoComDocker]
    public async Task Periodo_traz_so_os_dias_com_movimento_do_comerciante_em_ordem_de_data()
    {
        Aplicar(_comerciante, Dia1.AddDays(2), TipoLancamento.Credito, 30m);
        Aplicar(_comerciante, Dia1, TipoLancamento.Credito, 100m);
        Aplicar(_comerciante, Dia1, TipoLancamento.Debito, 40m);
        Aplicar(_comerciante, Dia1.AddDays(-1), TipoLancamento.Credito, 999m);   // fora do período
        Aplicar("outra-loja", Dia1, TipoLancamento.Credito, 500m);                // outro comerciante

        var saldos = await new ConsultaSaldosPostgres(ambiente.BancoConsolidado).ListarPeriodoAsync(_comerciante, Dia1, Dia1.AddDays(6));

        Assert.Collection(saldos,
            primeiro => Assert.Equal((Dia1, 100m, 40m, 60m, 2), (primeiro.Data, primeiro.TotalCreditos, primeiro.TotalDebitos, primeiro.Saldo, primeiro.QuantidadeLancamentos)),
            segundo => Assert.Equal((Dia1.AddDays(2), 30m, 0m, 30m, 1), (segundo.Data, segundo.TotalCreditos, segundo.TotalDebitos, segundo.Saldo, segundo.QuantidadeLancamentos)));
    }

    [FatoComDocker]
    public async Task Dia_sem_movimento_tem_saldo_zero()
    {
        var saldo = await new ConsultaSaldosPostgres(ambiente.BancoConsolidado).ObterAsync(_comerciante, Dia1);

        Assert.Equal((0m, 0, (DateTime?)null), (saldo.Saldo, saldo.QuantidadeLancamentos, saldo.AtualizadoEm));
    }
}
