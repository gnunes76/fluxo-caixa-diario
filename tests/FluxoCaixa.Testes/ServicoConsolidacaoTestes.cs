using FluxoCaixa.Comum;
using FluxoCaixa.Consolidado.Worker.Aplicacao;
using FluxoCaixa.Consolidado.Worker.Dados;

namespace FluxoCaixa.Testes;

/// <summary>Caso de uso da consolidação sem banco: repositório em memória que imita a idempotência do SQL.</summary>
public class ServicoConsolidacaoTestes
{
    private sealed class RepositorioEmMemoria : IRepositorioSaldos
    {
        private readonly HashSet<Guid> _processados = new();
        public Dictionary<(string, DateOnly), (decimal Creditos, decimal Debitos)> Saldos { get; } = new();

        public bool AplicarSeNovo(Guid eventId, string comercianteId, DateOnly data, decimal creditos, decimal debitos)
        {
            if (!_processados.Add(eventId)) return false;
            Saldos.TryGetValue((comercianteId, data), out var atual);
            Saldos[(comercianteId, data)] = (atual.Creditos + creditos, atual.Debitos + debitos);
            return true;
        }
    }

    private static readonly DateOnly Dia = new(2026, 12, 4);
    private readonly RepositorioEmMemoria _repositorio = new();
    private readonly ServicoConsolidacao _servico;

    public ServicoConsolidacaoTestes() => _servico = new ServicoConsolidacao(_repositorio);

    private static LancamentoRegistrado Evento(TipoLancamento tipo, decimal valor, Guid? eventId = null) =>
        new(eventId ?? Guid.NewGuid(), Guid.NewGuid(), "loja-1", tipo, valor, Dia, DateTime.UtcNow);

    [Fact]
    public void Credito_e_debito_somam_nas_colunas_certas()
    {
        _servico.Aplicar(Evento(TipoLancamento.Credito, 100m));
        _servico.Aplicar(Evento(TipoLancamento.Debito, 30m));

        Assert.Equal((100m, 30m), _repositorio.Saldos[("loja-1", Dia)]);
    }

    [Fact]
    public void Reentrega_do_mesmo_evento_nao_soma_de_novo()
    {
        var evento = Evento(TipoLancamento.Credito, 50m);

        Assert.True(_servico.Aplicar(evento));
        Assert.False(_servico.Aplicar(evento));
        Assert.Equal((50m, 0m), _repositorio.Saldos[("loja-1", Dia)]);
    }
}
