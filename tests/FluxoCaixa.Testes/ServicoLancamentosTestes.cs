using FluxoCaixa.Comum;
using FluxoCaixa.Lancamentos.Api.Aplicacao;
using FluxoCaixa.Lancamentos.Api.Dominio;

namespace FluxoCaixa.Testes;

/// <summary>
/// Testa os casos de uso sem banco e sem fila: o serviço depende de interfaces (DIP),
/// então aqui ele recebe um repositório em memória e um relógio fixo, com o fuso de Brasília.
/// </summary>
public class ServicoLancamentosTestes
{
    /// <summary>Brasília sem depender do sistema operacional (UTC−3; não há horário de verão desde 2019).</summary>
    private static readonly TimeZoneInfo Brasilia =
        TimeZoneInfo.CreateCustomTimeZone("Brasilia-teste", TimeSpan.FromHours(-3), "Brasília", "Brasília");

    private sealed class RelogioFixo(DateTimeOffset agoraUtc) : TimeProvider
    {
        public override DateTimeOffset GetUtcNow() => agoraUtc;
        public override TimeZoneInfo LocalTimeZone => Brasilia;
    }

    private sealed class RepositorioEmMemoria : IRepositorioLancamentos
    {
        public List<(Lancamento Lancamento, LancamentoRegistrado Evento)> Gravados { get; } = new();
        public List<ReprocessamentoSolicitado> PedidosDeReprocessamento { get; } = new();

        public Task<bool> TentarGravarAsync(Lancamento lancamento, LancamentoRegistrado evento)
        {
            if (lancamento.EstornoDe is { } original && Gravados.Any(gravado => gravado.Lancamento.EstornoDe == original))
                return Task.FromResult(false);
            Gravados.Add((lancamento, evento));
            return Task.FromResult(true);
        }

        public Task<Lancamento?> ObterAsync(string comercianteId, Guid id) =>
            Task.FromResult(Gravados.Select(gravado => gravado.Lancamento)
                .FirstOrDefault(lancamento => lancamento.Id == id && lancamento.ComercianteId == comercianteId));

        public Task<IReadOnlyList<Lancamento>> ListarDoDiaAsync(string comercianteId, DateOnly data) =>
            Task.FromResult<IReadOnlyList<Lancamento>>(Gravados.Select(gravado => gravado.Lancamento)
                .Where(lancamento => lancamento.ComercianteId == comercianteId && lancamento.DataCompetencia == data).ToList());

        public Task<bool> ExisteEstornoAsync(Guid lancamentoId) =>
            Task.FromResult(Gravados.Any(gravado => gravado.Lancamento.EstornoDe == lancamentoId));

        public Task<int> SolicitarReprocessamentoAsync(ReprocessamentoSolicitado pedido)
        {
            PedidosDeReprocessamento.Add(pedido);
            return Task.FromResult(Gravados.Count(gravado =>
                gravado.Evento.ComercianteId == pedido.ComercianteId && gravado.Evento.DataCompetencia == pedido.Data));
        }
    }

    private static readonly DateOnly Hoje = new(2026, 12, 3);
    private readonly RepositorioEmMemoria _repositorio = new();

    /// <summary>15h UTC de 03/12 = meio-dia em Brasília, o mesmo dia nos dois fusos.</summary>
    private ServicoLancamentos Servico(DateTimeOffset? agoraUtc = null) =>
        new(_repositorio, new RelogioFixo(agoraUtc ?? new DateTimeOffset(2026, 12, 3, 15, 0, 0, TimeSpan.Zero)));

    private Task<ResultadoOperacao> Registrar(string comerciante = "loja-1", decimal valor = 100m, DateOnly? data = null) =>
        Servico().RegistrarAsync(comerciante, new NovoLancamento(TipoLancamento.Credito, valor, data ?? Hoje, "Venda"));

    [Fact]
    public async Task Registrar_grava_o_lancamento_junto_com_o_evento()
    {
        var resultado = await Registrar();

        Assert.Equal(StatusOperacao.Ok, resultado.Status);
        var (lancamento, evento) = Assert.Single(_repositorio.Gravados);
        Assert.Equal(lancamento.Id, evento.LancamentoId);
        Assert.Equal(100m, evento.Valor);
    }

    [Fact]
    public async Task Registrar_invalido_nao_grava_nada()
    {
        var resultado = await Registrar(valor: 0m);

        Assert.Equal(StatusOperacao.Invalido, resultado.Status);
        Assert.Empty(_repositorio.Gravados);
    }

    [Fact]
    public async Task Hoje_e_o_dia_do_caixa_no_fuso_do_comerciante_e_nao_o_dia_em_utc()
    {
        // 01h UTC de 04/12 = 22h de 03/12 em Brasília: para a loja, ainda é dia 03.
        var servico = Servico(new DateTimeOffset(2026, 12, 4, 1, 0, 0, TimeSpan.Zero));

        var doDia03 = await servico.RegistrarAsync("loja-1", new NovoLancamento(TipoLancamento.Credito, 10m, new DateOnly(2026, 12, 3), null));
        var doDia04 = await servico.RegistrarAsync("loja-1", new NovoLancamento(TipoLancamento.Credito, 10m, new DateOnly(2026, 12, 4), null));

        Assert.Equal(StatusOperacao.Ok, doDia03.Status);
        Assert.Equal(StatusOperacao.Invalido, doDia04.Status); // 04/12 ainda é futuro na loja
        Assert.Equal(new DateTime(2026, 12, 4, 1, 0, 0, DateTimeKind.Utc), doDia03.Lancamento!.CriadoEmUtc); // instante segue em UTC
    }

    [Fact]
    public async Task Estornar_gera_lancamento_oposto_e_evento_que_zera_o_efeito_no_saldo()
    {
        var original = (await Registrar(valor: 80m)).Lancamento!;

        var resultado = await Servico().EstornarAsync("loja-1", original.Id);

        Assert.Equal(StatusOperacao.Ok, resultado.Status);
        Assert.Equal(original.Id, resultado.Lancamento!.EstornoDe);
        var creditos = _repositorio.Gravados.Where(gravado => gravado.Evento.Tipo == TipoLancamento.Credito).Sum(gravado => gravado.Evento.Valor);
        var debitos = _repositorio.Gravados.Where(gravado => gravado.Evento.Tipo == TipoLancamento.Debito).Sum(gravado => gravado.Evento.Valor);
        Assert.Equal(0m, creditos - debitos);
    }

    [Fact]
    public async Task Estornar_duas_vezes_e_conflito()
    {
        var original = (await Registrar()).Lancamento!;
        await Servico().EstornarAsync("loja-1", original.Id);

        var segunda = await Servico().EstornarAsync("loja-1", original.Id);

        Assert.Equal(StatusOperacao.Conflito, segunda.Status);
        Assert.Equal(2, _repositorio.Gravados.Count);
    }

    [Fact]
    public async Task Estornar_lancamento_de_outro_comerciante_e_nao_encontrado()
    {
        var original = (await Registrar(comerciante: "loja-1")).Lancamento!;

        var resultado = await Servico().EstornarAsync("loja-2", original.Id);

        Assert.Equal(StatusOperacao.NaoEncontrado, resultado.Status);
    }

    [Fact]
    public async Task Estornar_um_estorno_e_invalido()
    {
        var original = (await Registrar()).Lancamento!;
        var estorno = (await Servico().EstornarAsync("loja-1", original.Id)).Lancamento!;

        var resultado = await Servico().EstornarAsync("loja-1", estorno.Id);

        Assert.Equal(StatusOperacao.Invalido, resultado.Status);
    }

    [Fact]
    public async Task Reprocessar_o_dia_registra_o_pedido_do_comerciante_e_informa_os_eventos_reenviados()
    {
        await Registrar(comerciante: "loja-1");
        await Registrar(comerciante: "loja-1");
        await Registrar(comerciante: "loja-2");

        var resultado = await Servico().SolicitarReprocessamentoAsync("loja-1", Hoje);

        Assert.True(resultado.Aceito);
        Assert.Equal(2, resultado.EventosReenviados);
        var pedido = Assert.Single(_repositorio.PedidosDeReprocessamento);
        Assert.Equal(("loja-1", Hoje), (pedido.ComercianteId, pedido.Data));
    }

    [Fact]
    public async Task Reprocessar_dia_futuro_e_recusado()
    {
        var resultado = await Servico().SolicitarReprocessamentoAsync("loja-1", Hoje.AddDays(1));

        Assert.False(resultado.Aceito);
        Assert.Empty(_repositorio.PedidosDeReprocessamento);
    }
}
