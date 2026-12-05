using FluxoCaixa.Comum;

namespace FluxoCaixa.Consolidado.Worker.Dominio;

/// <summary>
/// Porta de persistência da consolidação (DDD + DIP): o domínio define o que precisa, e a infraestrutura
/// (Dados/RepositorioSaldos, em PostgreSQL) implementa. O serviço de aplicação não conhece SQL.
/// </summary>
public interface IRepositorioSaldos
{
    /// <summary>
    /// Em uma transação: registra o evento como processado (com tipo e valor) e soma as parcelas no saldo do dia.
    /// Se o evento já tinha sido processado, não soma de novo e retorna false (ADR-0003).
    /// </summary>
    bool AplicarSeNovo(LancamentoRegistrado evento, Parcelas parcelas);

    /// <summary>
    /// Recalcula o saldo do dia a partir dos eventos já registrados, substituindo o valor guardado (ADR-0008).
    /// Corrige qualquer divergência da projeção; chamar duas vezes dá o mesmo resultado.
    /// </summary>
    TotaisDoDia ReconstruirDia(string comercianteId, DateOnly data);
}
