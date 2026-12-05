using FluxoCaixa.Comum;
using FluxoCaixa.Consolidado.Worker.Aplicacao;
using FluxoCaixa.Consolidado.Worker.Dominio;

namespace FluxoCaixa.Testes;

/// <summary>
/// Casos de uso da consolidação sem banco: repositório em memória que imita o SQL (idempotência por eventId
/// e registro dos eventos aplicados). O comportamento real, em PostgreSQL, é verificado nos testes de integração.
/// </summary>
public class ServicoConsolidacaoTestes
{
    private sealed class RepositorioEmMemoria : IRepositorioSaldos
    {
        private readonly Dictionary<Guid, LancamentoRegistrado> _aplicados = new();
        public Dictionary<(string Comerciante, DateOnly Data), TotaisDoDia> Saldos { get; } = new();

        public bool AplicarSeNovo(LancamentoRegistrado evento, Parcelas parcelas)
        {
            if (!_aplicados.TryAdd(evento.EventId, evento)) return false;
            var chave = (evento.ComercianteId, evento.DataCompetencia);
            Saldos.TryGetValue(chave, out var atual);
            Saldos[chave] = new TotaisDoDia(atual.Creditos + parcelas.Creditos, atual.Debitos + parcelas.Debitos, atual.Quantidade + 1);
            return true;
        }

        public TotaisDoDia ReconstruirDia(string comercianteId, DateOnly data)
        {
            var totais = CalculoSaldo.Totais(_aplicados.Values
                .Where(evento => evento.ComercianteId == comercianteId && evento.DataCompetencia == data)
                .Select(evento => (evento.Tipo, evento.Valor)));
            Saldos[(comercianteId, data)] = totais;
            return totais;
        }
    }

    private static readonly DateOnly Dia = new(2026, 12, 4);
    private readonly RepositorioEmMemoria _repositorio = new();
    private readonly ServicoConsolidacao _servico;

    public ServicoConsolidacaoTestes() => _servico = new ServicoConsolidacao(_repositorio);

    private static LancamentoRegistrado Evento(TipoLancamento tipo, decimal valor) =>
        new(Guid.NewGuid(), Guid.NewGuid(), "loja-1", tipo, valor, Dia, DateTime.UtcNow);

    [Fact]
    public void Credito_e_debito_somam_nas_colunas_certas()
    {
        _servico.Aplicar(Evento(TipoLancamento.Credito, 100m));
        _servico.Aplicar(Evento(TipoLancamento.Debito, 30m));

        Assert.Equal(new TotaisDoDia(100m, 30m, 2), _repositorio.Saldos[("loja-1", Dia)]);
    }

    [Fact]
    public void Reentrega_do_mesmo_evento_nao_soma_de_novo()
    {
        var evento = Evento(TipoLancamento.Credito, 50m);

        Assert.True(_servico.Aplicar(evento));
        Assert.False(_servico.Aplicar(evento));
        Assert.Equal(new TotaisDoDia(50m, 0m, 1), _repositorio.Saldos[("loja-1", Dia)]);
    }

    [Fact]
    public void Reconstrucao_recalcula_o_saldo_divergente_a_partir_dos_eventos_aplicados()
    {
        _servico.Aplicar(Evento(TipoLancamento.Credito, 100m));
        _servico.Aplicar(Evento(TipoLancamento.Debito, 40m));
        _repositorio.Saldos[("loja-1", Dia)] = new TotaisDoDia(999m, 0m, 7); // projeção corrompida

        var totais = _servico.Reconstruir(new ReprocessamentoSolicitado(Guid.NewGuid(), "loja-1", Dia, DateTime.UtcNow));

        Assert.Equal(new TotaisDoDia(100m, 40m, 2), totais);
        Assert.Equal(totais, _repositorio.Saldos[("loja-1", Dia)]);
    }
}
