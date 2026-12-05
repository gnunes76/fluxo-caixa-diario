using Dapper;
using FluxoCaixa.Comum;
using FluxoCaixa.Consolidado.Worker.Dados;
using FluxoCaixa.Consolidado.Worker.Dominio;

namespace FluxoCaixa.Testes.Integracao;

/// <summary>O SQL da consolidação contra um PostgreSQL real: idempotência, concorrência e reconstrução do dia.</summary>
[Collection(ColecaoIntegracao.Nome)]
public sealed class RepositorioSaldosTestes(AmbienteIntegracao ambiente)
{
    private static readonly DateOnly Dia = new(2026, 12, 1);
    private readonly string _comerciante = $"loja-{Guid.NewGuid():N}";

    private RepositorioSaldos Repositorio() => new(ambiente.BancoConsolidado);

    private LancamentoRegistrado Evento(TipoLancamento tipo, decimal valor) =>
        new(Guid.NewGuid(), Guid.NewGuid(), _comerciante, tipo, valor, Dia, DateTime.UtcNow);

    private bool Aplicar(LancamentoRegistrado evento) =>
        Repositorio().AplicarSeNovo(evento, CalculoSaldo.Parcelas(evento.Tipo, evento.Valor));

    private async Task<TotaisDoDia> SaldoGuardadoAsync()
    {
        await using var conexao = await ambiente.BancoConsolidado.OpenConnectionAsync();
        var (creditos, debitos, quantidade) = await conexao.QuerySingleAsync<(decimal, decimal, int)>(
            "SELECT total_creditos, total_debitos, quantidade_lancamentos FROM saldo_diario WHERE comerciante_id = @_comerciante AND data = @dia::date",
            new { _comerciante, dia = Dia.ToDateTime(TimeOnly.MinValue) });
        return new TotaisDoDia(creditos, debitos, quantidade);
    }

    [FatoComDocker]
    public async Task Mesmo_evento_aplicado_duas_vezes_conta_uma_vez()
    {
        var evento = Evento(TipoLancamento.Credito, 100m);

        Assert.True(Aplicar(evento));
        Assert.False(Aplicar(evento));

        Assert.Equal(new TotaisDoDia(100m, 0m, 1), await SaldoGuardadoAsync());
    }

    [FatoComDocker]
    public async Task Eventos_e_reentregas_em_paralelo_somam_cada_lancamento_uma_unica_vez()
    {
        // 20 créditos de 10 e 10 débitos de 5, cada evento entregue duas vezes, tudo ao mesmo tempo.
        var eventos = Enumerable.Range(0, 20).Select(_ => Evento(TipoLancamento.Credito, 10m))
            .Concat(Enumerable.Range(0, 10).Select(_ => Evento(TipoLancamento.Debito, 5m)))
            .ToList();

        var aplicados = await Task.WhenAll(eventos.Concat(eventos).Select(evento => Task.Run(() => Aplicar(evento))));

        Assert.Equal(eventos.Count, aplicados.Count(aplicado => aplicado));
        Assert.Equal(new TotaisDoDia(200m, 50m, 30), await SaldoGuardadoAsync());
    }

    [FatoComDocker]
    public async Task Reconstrucao_corrige_saldo_divergente_a_partir_dos_eventos_registrados()
    {
        Aplicar(Evento(TipoLancamento.Credito, 100m));
        Aplicar(Evento(TipoLancamento.Credito, 20.50m));
        Aplicar(Evento(TipoLancamento.Debito, 40m));
        await using (var conexao = await ambiente.BancoConsolidado.OpenConnectionAsync())
            await conexao.ExecuteAsync( // projeção corrompida (erro manual, bug, restauração parcial...)
                "UPDATE saldo_diario SET total_creditos = 999, quantidade_lancamentos = 7 WHERE comerciante_id = @_comerciante",
                new { _comerciante });

        var totais = Repositorio().ReconstruirDia(_comerciante, Dia);

        Assert.Equal(new TotaisDoDia(120.50m, 40m, 3), totais);
        Assert.Equal(totais, await SaldoGuardadoAsync());
        Assert.Equal(totais, Repositorio().ReconstruirDia(_comerciante, Dia)); // reconstruir de novo não muda nada
    }
}
