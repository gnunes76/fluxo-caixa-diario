using FluxoCaixa.Comum;

namespace FluxoCaixa.Lancamentos.Api.Dominio;

/// <summary>
/// Porta de persistência do domínio (DDD + DIP): o domínio define o que precisa, e a infraestrutura
/// (Dados/RepositorioLancamentos, em PostgreSQL) implementa. Assim a aplicação depende do domínio,
/// nunca do banco, e os testes de caso de uso usam uma implementação em memória.
/// </summary>
public interface IRepositorioLancamentos
{
    /// <summary>Grava o lançamento e o evento (outbox) na mesma transação. Retorna false se o lançamento já tiver sido estornado.</summary>
    Task<bool> TentarGravarAsync(Lancamento lancamento, LancamentoRegistrado evento);

    Task<Lancamento?> ObterAsync(string comercianteId, Guid id);

    Task<IReadOnlyList<Lancamento>> ListarDoDiaAsync(string comercianteId, DateOnly data);

    Task<bool> ExisteEstornoAsync(Guid lancamentoId);

    /// <summary>
    /// Em uma transação: marca os eventos já publicados do comerciante naquele dia para serem enviados de novo
    /// e grava o pedido de reprocessamento no outbox (ADR-0008). Retorna quantos eventos serão reenviados.
    /// </summary>
    Task<int> SolicitarReprocessamentoAsync(ReprocessamentoSolicitado pedido);
}
