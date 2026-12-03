using System.Globalization;

namespace FluxoCaixa.Lancamentos.Api.Dominio;

/// <summary>
/// Value object: um valor monetário sempre positivo e com no máximo 2 casas decimais.
/// Se existe um Dinheiro, ele é válido — a regra mora aqui, e não espalhada pelo código.
/// </summary>
public readonly record struct Dinheiro
{
    public decimal Montante { get; }

    private Dinheiro(decimal montante) => Montante = montante;

    public static (Dinheiro? Dinheiro, string? Erro) Criar(decimal montante)
    {
        if (montante <= 0) return (null, "Valor deve ser maior que zero.");
        if (decimal.Round(montante, 2) != montante) return (null, "Valor deve ter no máximo 2 casas decimais.");
        return (new Dinheiro(montante), null);
    }

    /// <summary>Somente para dados que já foram validados ao entrar (lidos do banco).</summary>
    public static Dinheiro Reconstituir(decimal montante) => new(montante);

    public override string ToString() => Montante.ToString("0.00", CultureInfo.InvariantCulture);
}
