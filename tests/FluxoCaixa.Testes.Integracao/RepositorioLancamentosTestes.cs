using Dapper;
using FluxoCaixa.Comum;
using FluxoCaixa.Lancamentos.Api.Dados;
using FluxoCaixa.Lancamentos.Api.Dominio;

namespace FluxoCaixa.Testes.Integracao;

/// <summary>O SQL de Lançamentos contra um PostgreSQL real: outbox na mesma transação, estorno único e reenvio.</summary>
[Collection(ColecaoIntegracao.Nome)]
public sealed class RepositorioLancamentosTestes(AmbienteIntegracao ambiente)
{
    private static readonly DateOnly Ontem = DateOnly.FromDateTime(DateTime.UtcNow).AddDays(-1);

    /// <summary>
    /// Instante em segundos inteiros: o PostgreSQL guarda microssegundos e o .NET, frações de 100 ns.
    /// Com DateTime.UtcNow, o valor lido de volta poderia diferir do gravado na última casa.
    /// </summary>
    private static readonly DateTime Agora = new(2026, 12, 1, 12, 0, 0, DateTimeKind.Utc);
    private readonly string _comerciante = $"loja-{Guid.NewGuid():N}";

    private RepositorioLancamentos Repositorio() => new(ambiente.BancoLancamentos);

    private Lancamento NovoLancamento(decimal valor = 10m, DateOnly? data = null, string? comerciante = null) =>
        Lancamento.Criar(comerciante ?? _comerciante, TipoLancamento.Credito, valor, data ?? Ontem, "teste", Ontem, Agora).Lancamento!;

    private async Task<long> ContarAsync(string sql, object parametros)
    {
        await using var conexao = await ambiente.BancoLancamentos.OpenConnectionAsync();
        return await conexao.ExecuteScalarAsync<long>(sql, parametros);
    }

    [FatoComDocker]
    public async Task Gravar_lancamento_grava_o_evento_no_outbox_na_mesma_transacao()
    {
        var lancamento = NovoLancamento(valor: 42.50m);
        var evento = lancamento.ParaEvento();

        Assert.True(await Repositorio().TentarGravarAsync(lancamento, evento));

        Assert.Equal(lancamento, await Repositorio().ObterAsync(_comerciante, lancamento.Id));
        Assert.Equal(1, await ContarAsync(
            "SELECT count(*) FROM outbox WHERE event_id = @EventId AND publicado_em IS NULL AND payload->>'lancamentoId' = @Id",
            new { evento.EventId, Id = lancamento.Id.ToString() }));
    }

    [FatoComDocker]
    public async Task Dois_estornos_simultaneos_do_mesmo_lancamento_so_um_e_gravado()
    {
        var original = NovoLancamento();
        await Repositorio().TentarGravarAsync(original, original.ParaEvento());
        var primeiro = original.Estornar(Agora).Estorno!;
        var segundo = original.Estornar(Agora).Estorno!;

        var resultados = await Task.WhenAll(
            Repositorio().TentarGravarAsync(primeiro, primeiro.ParaEvento()),
            Repositorio().TentarGravarAsync(segundo, segundo.ParaEvento()));

        Assert.Single(resultados, gravado => gravado);
        Assert.Equal(1, await ContarAsync("SELECT count(*) FROM lancamento WHERE estorno_de = @Id", new { original.Id }));
        // O pedido recusado não deixa evento órfão no outbox: a transação dele foi desfeita.
        Assert.Equal(2, await ContarAsync("SELECT count(*) FROM outbox WHERE payload->>'comercianteId' = @comerciante",
            new { comerciante = _comerciante }));
    }

    [FatoComDocker]
    public async Task Consulta_nao_enxerga_lancamento_de_outro_comerciante()
    {
        var lancamento = NovoLancamento();
        await Repositorio().TentarGravarAsync(lancamento, lancamento.ParaEvento());

        Assert.Null(await Repositorio().ObterAsync("outra-loja", lancamento.Id));
        Assert.Empty(await Repositorio().ListarDoDiaAsync("outra-loja", Ontem));
        Assert.Single(await Repositorio().ListarDoDiaAsync(_comerciante, Ontem));
    }

    [FatoComDocker]
    public async Task Reprocessamento_marca_para_reenvio_so_os_eventos_do_comerciante_no_dia_e_grava_o_pedido()
    {
        var outraLoja = $"loja-{Guid.NewGuid():N}";
        foreach (var lancamento in new[]
                 {
                     NovoLancamento(), NovoLancamento(),                 // do comerciante, no dia: reenviados
                     NovoLancamento(data: Ontem.AddDays(-1)),            // do comerciante, outro dia: não
                     NovoLancamento(comerciante: outraLoja)              // outro comerciante: não
                 })
            await Repositorio().TentarGravarAsync(lancamento, lancamento.ParaEvento());
        await using (var conexao = await ambiente.BancoLancamentos.OpenConnectionAsync())
            await conexao.ExecuteAsync("UPDATE outbox SET publicado_em = now() WHERE payload->>'comercianteId' IN (@_comerciante, @outraLoja)",
                new { _comerciante, outraLoja });

        var pedido = new ReprocessamentoSolicitado(Guid.NewGuid(), _comerciante, Ontem, Agora);
        var reenviados = await Repositorio().SolicitarReprocessamentoAsync(pedido);

        Assert.Equal(2, reenviados);
        Assert.Equal(2, await ContarAsync(
            "SELECT count(*) FROM outbox WHERE publicado_em IS NULL AND tipo_evento = 'LancamentoRegistrado' AND payload->>'comercianteId' IN (@_comerciante, @outraLoja)",
            new { _comerciante, outraLoja }));
        Assert.Equal(1, await ContarAsync(
            "SELECT count(*) FROM outbox WHERE event_id = @EventId AND tipo_evento = 'ReprocessamentoSolicitado' AND publicado_em IS NULL",
            new { pedido.EventId }));
    }
}
