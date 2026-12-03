using FluxoCaixa.Comum;
using FluxoCaixa.Lancamentos.Api.Aplicacao;
using FluxoCaixa.Lancamentos.Api.Dados;
using FluxoCaixa.Lancamentos.Api.Dominio;

namespace FluxoCaixa.Testes;

/// <summary>
/// Testa os casos de uso sem banco e sem fila: o serviço depende de interfaces (DIP),
/// então aqui ele recebe um repositório em memória e um relógio fixo.
/// </summary>
public class ServicoLancamentosTestes
{
    private sealed class RelogioFixo(DateTimeOffset agora) : TimeProvider
    {
        public override DateTimeOffset GetUtcNow() => agora;
    }

    private sealed class RepositorioEmMemoria : IRepositorioLancamentos
    {
        public List<(Lancamento Lancamento, LancamentoRegistrado Evento)> Gravados { get; } = new();

        public Task<bool> TentarGravarAsync(Lancamento lancamento, LancamentoRegistrado evento)
        {
            if (lancamento.EstornoDe is { } original && Gravados.Any(g => g.Lancamento.EstornoDe == original))
                return Task.FromResult(false);
            Gravados.Add((lancamento, evento));
            return Task.FromResult(true);
        }

        public Task<Lancamento?> ObterAsync(string comercianteId, Guid id) =>
            Task.FromResult(Gravados.Select(g => g.Lancamento).FirstOrDefault(l => l.Id == id && l.ComercianteId == comercianteId));

        public Task<IReadOnlyList<Lancamento>> ListarDoDiaAsync(string comercianteId, DateOnly data) =>
            Task.FromResult<IReadOnlyList<Lancamento>>(Gravados.Select(g => g.Lancamento)
                .Where(l => l.ComercianteId == comercianteId && l.DataCompetencia == data).ToList());

        public Task<bool> ExisteEstornoAsync(Guid lancamentoId) =>
            Task.FromResult(Gravados.Any(g => g.Lancamento.EstornoDe == lancamentoId));
    }

    private static readonly DateOnly Hoje = new(2026, 12, 3);
    private readonly RepositorioEmMemoria _repositorio = new();
    private readonly ServicoLancamentos _servico;

    public ServicoLancamentosTestes() =>
        _servico = new ServicoLancamentos(_repositorio, new RelogioFixo(new DateTimeOffset(2026, 12, 3, 15, 0, 0, TimeSpan.Zero)));

    private Task<ResultadoOperacao> Registrar(string comerciante = "loja-1", decimal valor = 100m) =>
        _servico.RegistrarAsync(comerciante, new NovoLancamento(TipoLancamento.Credito, valor, Hoje, "Venda"));

    [Fact]
    public async Task Registrar_grava_o_lancamento_junto_com_o_evento()
    {
        var r = await Registrar();

        Assert.Equal(StatusOperacao.Ok, r.Status);
        var (lancamento, evento) = Assert.Single(_repositorio.Gravados);
        Assert.Equal(lancamento.Id, evento.LancamentoId);
        Assert.Equal(100m, evento.Valor);
    }

    [Fact]
    public async Task Registrar_invalido_nao_grava_nada()
    {
        var r = await Registrar(valor: 0m);

        Assert.Equal(StatusOperacao.Invalido, r.Status);
        Assert.Empty(_repositorio.Gravados);
    }

    [Fact]
    public async Task Estornar_gera_lancamento_oposto_e_evento_que_zera_o_efeito_no_saldo()
    {
        var original = (await Registrar(valor: 80m)).Lancamento!;

        var r = await _servico.EstornarAsync("loja-1", original.Id);

        Assert.Equal(StatusOperacao.Ok, r.Status);
        Assert.Equal(original.Id, r.Lancamento!.EstornoDe);
        var creditos = _repositorio.Gravados.Where(g => g.Evento.Tipo == TipoLancamento.Credito).Sum(g => g.Evento.Valor);
        var debitos = _repositorio.Gravados.Where(g => g.Evento.Tipo == TipoLancamento.Debito).Sum(g => g.Evento.Valor);
        Assert.Equal(0m, creditos - debitos);
    }

    [Fact]
    public async Task Estornar_duas_vezes_e_conflito()
    {
        var original = (await Registrar()).Lancamento!;
        await _servico.EstornarAsync("loja-1", original.Id);

        var segunda = await _servico.EstornarAsync("loja-1", original.Id);

        Assert.Equal(StatusOperacao.Conflito, segunda.Status);
        Assert.Equal(2, _repositorio.Gravados.Count);
    }

    [Fact]
    public async Task Estornar_lancamento_de_outro_comerciante_e_nao_encontrado()
    {
        var original = (await Registrar(comerciante: "loja-1")).Lancamento!;

        var r = await _servico.EstornarAsync("loja-2", original.Id);

        Assert.Equal(StatusOperacao.NaoEncontrado, r.Status);
    }

    [Fact]
    public async Task Estornar_um_estorno_e_invalido()
    {
        var original = (await Registrar()).Lancamento!;
        var estorno = (await _servico.EstornarAsync("loja-1", original.Id)).Lancamento!;

        var r = await _servico.EstornarAsync("loja-1", estorno.Id);

        Assert.Equal(StatusOperacao.Invalido, r.Status);
    }
}
