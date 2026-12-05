using FluxoCaixa.Comum;
using FluxoCaixa.Lancamentos.Api.Dominio;

namespace FluxoCaixa.Testes;

/// <summary>Regras de negócio da entidade Lancamento: criação válida, rejeições e estorno.</summary>
public class LancamentoTestes
{
    private static readonly DateOnly Hoje = new(2026, 12, 2);
    private static readonly DateTime Agora = new(2026, 12, 2, 15, 0, 0, DateTimeKind.Utc);

    private static (Lancamento? Lancamento, IReadOnlyList<string> Erros) Criar(
        decimal valor = 10m, DateOnly? data = null, string? descricao = "Venda", TipoLancamento tipo = TipoLancamento.Credito) =>
        Lancamento.Criar("comerciante-1", tipo, valor, data ?? Hoje, descricao, Hoje, Agora);

    [Fact]
    public void Lancamento_valido_e_criado_sem_erros()
    {
        var (lancamento, erros) = Criar(valor: 150.75m);

        Assert.Empty(erros);
        Assert.NotNull(lancamento);
        Assert.Equal(150.75m, lancamento!.Valor.Montante);
        Assert.Equal("comerciante-1", lancamento.ComercianteId);
    }

    [Theory]
    [InlineData(0)]
    [InlineData(-1)]
    public void Valor_zero_ou_negativo_e_rejeitado(int valor)
    {
        var (lancamento, erros) = Criar(valor: valor);
        Assert.Null(lancamento);
        Assert.Contains(erros, erro => erro.Contains("maior que zero"));
    }

    [Fact]
    public void Valor_com_mais_de_duas_casas_e_rejeitado()
    {
        var (_, erros) = Criar(valor: 10.123m);
        Assert.Contains(erros, erro => erro.Contains("2 casas"));
    }

    [Fact]
    public void Data_futura_e_rejeitada()
    {
        var (_, erros) = Criar(data: Hoje.AddDays(1));
        Assert.Contains(erros, erro => erro.Contains("futura"));
    }

    [Fact]
    public void Descricao_acima_do_limite_e_rejeitada()
    {
        var (_, erros) = Criar(descricao: new string('x', Lancamento.TamanhoMaximoDescricao + 1));
        Assert.Contains(erros, erro => erro.Contains("Descrição"));
    }

    [Fact]
    public void Evento_carrega_os_dados_do_lancamento_e_tem_id_proprio()
    {
        var (lancamento, _) = Criar(valor: 42m, tipo: TipoLancamento.Debito);
        var evento = lancamento!.ParaEvento();

        Assert.Equal(lancamento.Id, evento.LancamentoId);
        Assert.Equal(TipoLancamento.Debito, evento.Tipo);
        Assert.Equal(42m, evento.Valor);
        Assert.NotEqual(Guid.Empty, evento.EventId);
        Assert.NotEqual(lancamento.Id, evento.EventId);
    }

    [Fact]
    public void Estorno_inverte_o_tipo_mantem_valor_e_data_e_aponta_o_original()
    {
        var (credito, _) = Criar(valor: 100m, tipo: TipoLancamento.Credito);
        var (estorno, erros) = credito!.Estornar(Agora.AddMinutes(5));

        Assert.Empty(erros);
        Assert.Equal(TipoLancamento.Debito, estorno!.Tipo);
        Assert.Equal(credito.Valor, estorno.Valor);
        Assert.Equal(credito.DataCompetencia, estorno.DataCompetencia);
        Assert.Equal(credito.Id, estorno.EstornoDe);
        Assert.True(estorno.EhEstorno);
        Assert.NotEqual(credito.Id, estorno.Id);
    }

    [Fact]
    public void Estorno_de_estorno_e_rejeitado()
    {
        var (debito, _) = Criar(tipo: TipoLancamento.Debito);
        var (estorno, _) = debito!.Estornar(Agora);
        var (estornoDoEstorno, erros) = estorno!.Estornar(Agora);

        Assert.Null(estornoDoEstorno);
        Assert.Contains(erros, erro => erro.Contains("não pode ser estornado"));
    }
}
