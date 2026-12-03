using FluxoCaixa.Comum;
using FluxoCaixa.Lancamentos.Api.Dados;
using FluxoCaixa.Lancamentos.Api.Dominio;

namespace FluxoCaixa.Lancamentos.Api.Aplicacao;

public sealed record NovoLancamento(TipoLancamento Tipo, decimal Valor, DateOnly DataCompetencia, string? Descricao);

public enum StatusOperacao { Ok, Invalido, NaoEncontrado, Conflito }

public sealed record ResultadoOperacao(StatusOperacao Status, Lancamento? Lancamento, IReadOnlyList<string> Erros)
{
    public static ResultadoOperacao Ok(Lancamento l) => new(StatusOperacao.Ok, l, Array.Empty<string>());
    public static ResultadoOperacao Invalido(IReadOnlyList<string> erros) => new(StatusOperacao.Invalido, null, erros);
    public static ResultadoOperacao NaoEncontrado() => new(StatusOperacao.NaoEncontrado, null, Array.Empty<string>());
    public static ResultadoOperacao Conflito(string erro) => new(StatusOperacao.Conflito, null, new[] { erro });
}

/// <summary>
/// Serviço de aplicação: orquestra os casos de uso (registrar, estornar).
/// Regras de negócio ficam no domínio; persistência fica atrás de IRepositorioLancamentos;
/// o relógio é injetado (TimeProvider) para os testes controlarem "hoje".
/// </summary>
public sealed class ServicoLancamentos(IRepositorioLancamentos repositorio, TimeProvider relogio)
{
    public async Task<ResultadoOperacao> RegistrarAsync(string comercianteId, NovoLancamento comando)
    {
        var agora = relogio.GetUtcNow().UtcDateTime;
        var (lancamento, erros) = Lancamento.Criar(comercianteId, comando.Tipo, comando.Valor, comando.DataCompetencia,
            comando.Descricao, DateOnly.FromDateTime(agora), agora);
        if (lancamento is null) return ResultadoOperacao.Invalido(erros);

        await repositorio.TentarGravarAsync(lancamento, lancamento.ParaEvento());
        return ResultadoOperacao.Ok(lancamento);
    }

    public async Task<ResultadoOperacao> EstornarAsync(string comercianteId, Guid lancamentoId)
    {
        // Busca sempre filtrando pelo comerciante do token: o lançamento de outro comerciante "não existe".
        var original = await repositorio.ObterAsync(comercianteId, lancamentoId);
        if (original is null) return ResultadoOperacao.NaoEncontrado();

        var (estorno, erros) = original.Estornar(relogio.GetUtcNow().UtcDateTime);
        if (estorno is null) return ResultadoOperacao.Invalido(erros);

        const string jaEstornado = "Este lançamento já foi estornado.";
        if (await repositorio.ExisteEstornoAsync(lancamentoId)) return ResultadoOperacao.Conflito(jaEstornado);

        // O índice único no banco garante a regra mesmo com dois pedidos simultâneos.
        if (!await repositorio.TentarGravarAsync(estorno, estorno.ParaEvento())) return ResultadoOperacao.Conflito(jaEstornado);
        return ResultadoOperacao.Ok(estorno);
    }

    public Task<Lancamento?> ObterAsync(string comercianteId, Guid id) => repositorio.ObterAsync(comercianteId, id);

    public Task<IReadOnlyList<Lancamento>> ListarDoDiaAsync(string comercianteId, DateOnly data) =>
        repositorio.ListarDoDiaAsync(comercianteId, data);
}
