using FluxoCaixa.Lancamentos.Api.Dominio;

namespace FluxoCaixa.Testes;

public class DinheiroTestes
{
    [Fact]
    public void Valor_valido_cria_dinheiro()
    {
        var (dinheiro, erro) = Dinheiro.Criar(10.50m);
        Assert.Null(erro);
        Assert.Equal(10.50m, dinheiro!.Value.Montante);
    }

    [Theory]
    [InlineData("0")]
    [InlineData("-5")]
    [InlineData("1.001")]
    public void Valor_invalido_nao_cria_dinheiro(string texto)
    {
        var (dinheiro, erro) = Dinheiro.Criar(decimal.Parse(texto, System.Globalization.CultureInfo.InvariantCulture));
        Assert.Null(dinheiro);
        Assert.NotNull(erro);
    }

    [Fact]
    public void Dinheiros_com_o_mesmo_montante_sao_iguais()
    {
        // Value object: igualdade pelo valor, não pela referência.
        Assert.Equal(Dinheiro.Criar(42m).Dinheiro, Dinheiro.Criar(42.00m).Dinheiro);
    }
}
