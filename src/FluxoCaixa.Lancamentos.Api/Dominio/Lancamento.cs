using FluxoCaixa.Comum;

namespace FluxoCaixa.Lancamentos.Api.Dominio;

/// <summary>Fato imutável: uma vez registrado, não muda. Correção = lançamento de estorno.</summary>
public sealed record Lancamento(
    Guid Id,
    string ComercianteId,
    TipoLancamento Tipo,
    decimal Valor,
    DateOnly DataCompetencia,
    string? Descricao,
    DateTime CriadoEmUtc)
{
    public const int TamanhoMaximoDescricao = 200;

    /// <summary>Valida as regras de negócio e cria o lançamento. "hoje" é recebido para facilitar o teste.</summary>
    public static (Lancamento? Lancamento, IReadOnlyList<string> Erros) Criar(
        string comercianteId, TipoLancamento tipo, decimal valor, DateOnly dataCompetencia,
        string? descricao, DateOnly hoje, DateTime agoraUtc)
    {
        var erros = new List<string>();
        if (string.IsNullOrWhiteSpace(comercianteId)) erros.Add("Comerciante não identificado.");
        if (!Enum.IsDefined(tipo)) erros.Add("Tipo deve ser Credito ou Debito.");
        if (valor <= 0) erros.Add("Valor deve ser maior que zero.");
        if (decimal.Round(valor, 2) != valor) erros.Add("Valor deve ter no máximo 2 casas decimais.");
        if (dataCompetencia > hoje) erros.Add("Data de competência não pode ser futura.");
        if (descricao is { Length: > TamanhoMaximoDescricao })
            erros.Add($"Descrição deve ter no máximo {TamanhoMaximoDescricao} caracteres.");

        if (erros.Count > 0) return (null, erros);

        var lancamento = new Lancamento(Guid.NewGuid(), comercianteId, tipo, valor, dataCompetencia,
            string.IsNullOrWhiteSpace(descricao) ? null : descricao.Trim(), agoraUtc);
        return (lancamento, erros);
    }

    public LancamentoRegistrado ParaEvento() =>
        new(Guid.NewGuid(), Id, ComercianteId, Tipo, Valor, DataCompetencia, CriadoEmUtc);
}
