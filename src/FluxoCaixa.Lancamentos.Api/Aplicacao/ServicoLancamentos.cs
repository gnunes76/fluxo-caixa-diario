using FluxoCaixa.Comum;
using FluxoCaixa.Lancamentos.Api.Dominio;

namespace FluxoCaixa.Lancamentos.Api.Aplicacao;

/// <summary>Dados de entrada do caso de uso "registrar lançamento", como chegam da requisição.</summary>
public sealed record NovoLancamento(TipoLancamento Tipo, decimal Valor, DateOnly DataCompetencia, string? Descricao);

/// <summary>Desfecho de um caso de uso, sem saber de HTTP; o Program.cs traduz cada um para um código HTTP.</summary>
public enum StatusOperacao { Ok, Invalido, NaoEncontrado, Conflito }

/// <summary>Resultado dos casos de uso que produzem um lançamento (registrar, estornar), com os erros de regra, se houver.</summary>
public sealed record ResultadoOperacao(StatusOperacao Status, Lancamento? Lancamento, IReadOnlyList<string> Erros)
{
    public static ResultadoOperacao Ok(Lancamento lancamento) => new(StatusOperacao.Ok, lancamento, Array.Empty<string>());
    public static ResultadoOperacao Invalido(IReadOnlyList<string> erros) => new(StatusOperacao.Invalido, null, erros);
    public static ResultadoOperacao NaoEncontrado() => new(StatusOperacao.NaoEncontrado, null, Array.Empty<string>());
    public static ResultadoOperacao Conflito(string erro) => new(StatusOperacao.Conflito, null, new[] { erro });
}

/// <summary>Resultado do pedido de reprocessamento: quantos eventos do dia serão reenviados, ou os erros de regra.</summary>
public sealed record ResultadoReprocessamento(int EventosReenviados, IReadOnlyList<string> Erros)
{
    public bool Aceito => Erros.Count == 0;
}

/// <summary>
/// Serviço de aplicação: orquestra os casos de uso (registrar, estornar, reprocessar o dia).
/// Regras de negócio ficam no domínio; persistência fica atrás de IRepositorioLancamentos;
/// o relógio é injetado (TimeProvider) para os testes controlarem "agora" e o fuso do comerciante.
/// </summary>
public sealed class ServicoLancamentos(IRepositorioLancamentos repositorio, TimeProvider relogio)
{
    private DateTime AgoraUtc => relogio.GetUtcNow().UtcDateTime;

    /// <summary>"Hoje" no fuso do comerciante (ADR-0009): é o dia do caixa da loja.</summary>
    private DateOnly Hoje => DateOnly.FromDateTime(relogio.GetLocalNow().DateTime);

    public async Task<ResultadoOperacao> RegistrarAsync(string comercianteId, NovoLancamento comando)
    {
        var (lancamento, erros) = Lancamento.Criar(comercianteId, comando.Tipo, comando.Valor, comando.DataCompetencia,
            comando.Descricao, Hoje, AgoraUtc);
        if (lancamento is null) return ResultadoOperacao.Invalido(erros);

        await repositorio.TentarGravarAsync(lancamento, lancamento.ParaEvento());
        return ResultadoOperacao.Ok(lancamento);
    }

    public async Task<ResultadoOperacao> EstornarAsync(string comercianteId, Guid lancamentoId)
    {
        // Busca sempre filtrando pelo comerciante do token: o lançamento de outro comerciante "não existe".
        var original = await repositorio.ObterAsync(comercianteId, lancamentoId);
        if (original is null) return ResultadoOperacao.NaoEncontrado();

        var (estorno, erros) = original.Estornar(AgoraUtc);
        if (estorno is null) return ResultadoOperacao.Invalido(erros);

        const string jaEstornado = "Este lançamento já foi estornado.";
        if (await repositorio.ExisteEstornoAsync(lancamentoId)) return ResultadoOperacao.Conflito(jaEstornado);

        // O índice único no banco garante a regra mesmo com dois pedidos simultâneos.
        if (!await repositorio.TentarGravarAsync(estorno, estorno.ParaEvento())) return ResultadoOperacao.Conflito(jaEstornado);
        return ResultadoOperacao.Ok(estorno);
    }

    /// <summary>
    /// Reprocessar o dia (ADR-0008): reenvia os eventos do dia e pede à Consolidação que reconstrua o saldo.
    /// Seguro a qualquer momento, porque os dois lados são idempotentes. Dia futuro não tem o que reprocessar.
    /// </summary>
    public async Task<ResultadoReprocessamento> SolicitarReprocessamentoAsync(string comercianteId, DateOnly data)
    {
        if (data > Hoje) return new ResultadoReprocessamento(0, new[] { "Data de reprocessamento não pode ser futura." });

        var pedido = new ReprocessamentoSolicitado(Guid.NewGuid(), comercianteId, data, AgoraUtc);
        return new ResultadoReprocessamento(await repositorio.SolicitarReprocessamentoAsync(pedido), Array.Empty<string>());
    }

    public Task<Lancamento?> ObterAsync(string comercianteId, Guid id) => repositorio.ObterAsync(comercianteId, id);

    public Task<IReadOnlyList<Lancamento>> ListarDoDiaAsync(string comercianteId, DateOnly data) =>
        repositorio.ListarDoDiaAsync(comercianteId, data);
}
