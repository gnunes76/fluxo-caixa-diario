using FluxoCaixa.Comum;

namespace FluxoCaixa.Lancamentos.Api.Dominio;

/// <summary>
/// Fato imutável: uma vez registrado, não muda. Correção = estorno (lançamento oposto ligado ao original).
/// </summary>
public sealed record Lancamento(
    Guid Id,
    string ComercianteId,
    TipoLancamento Tipo,
    Dinheiro Valor,
    DateOnly DataCompetencia,
    string? Descricao,
    DateTime CriadoEmUtc,
    Guid? EstornoDe = null)
{
    public const int TamanhoMaximoDescricao = 200;

    public bool EhEstorno => EstornoDe is not null;

    /// <summary>Valida as regras de negócio e cria o lançamento. "hoje" é recebido para facilitar o teste.</summary>
    public static (Lancamento? Lancamento, IReadOnlyList<string> Erros) Criar(
        string comercianteId, TipoLancamento tipo, decimal valor, DateOnly dataCompetencia,
        string? descricao, DateOnly hoje, DateTime agoraUtc)
    {
        var erros = new List<string>();
        if (string.IsNullOrWhiteSpace(comercianteId)) erros.Add("Comerciante não identificado.");
        if (!Enum.IsDefined(tipo)) erros.Add("Tipo deve ser Credito ou Debito.");
        var (dinheiro, erroValor) = Dinheiro.Criar(valor);
        if (erroValor is not null) erros.Add(erroValor);
        if (dataCompetencia > hoje) erros.Add("Data de competência não pode ser futura.");
        if (descricao is { Length: > TamanhoMaximoDescricao })
            erros.Add($"Descrição deve ter no máximo {TamanhoMaximoDescricao} caracteres.");

        if (erros.Count > 0 || dinheiro is null) return (null, erros);

        var lancamento = new Lancamento(Guid.NewGuid(), comercianteId, tipo, dinheiro.Value, dataCompetencia,
            string.IsNullOrWhiteSpace(descricao) ? null : descricao.Trim(), agoraUtc);
        return (lancamento, erros);
    }

    /// <summary>
    /// Estorno: lançamento do tipo oposto, mesmo valor e mesma data de competência do original,
    /// para corrigir o saldo daquele dia mantendo a trilha de auditoria. Um estorno não pode ser estornado.
    /// </summary>
    public (Lancamento? Estorno, IReadOnlyList<string> Erros) Estornar(DateTime agoraUtc)
    {
        if (EhEstorno) return (null, new[] { "Um estorno não pode ser estornado." });

        var tipoOposto = Tipo == TipoLancamento.Credito ? TipoLancamento.Debito : TipoLancamento.Credito;
        var estorno = new Lancamento(Guid.NewGuid(), ComercianteId, tipoOposto, Valor, DataCompetencia,
            $"Estorno do lançamento {Id}", agoraUtc, EstornoDe: Id);
        return (estorno, Array.Empty<string>());
    }

    public LancamentoRegistrado ParaEvento() =>
        new(Guid.NewGuid(), Id, ComercianteId, Tipo, Valor.Montante, DataCompetencia, CriadoEmUtc);
}
