using Dapper;
using Npgsql;

namespace FluxoCaixa.Consolidado.Worker.Dados;

/// <summary>Porta de persistência da consolidação (DIP): o serviço depende desta interface, não do PostgreSQL.</summary>
public interface IRepositorioSaldos
{
    /// <summary>
    /// Em uma transação: registra o evento como processado e soma as parcelas no saldo do dia.
    /// Se o evento já tinha sido processado, não soma de novo e retorna false (ADR-0003).
    /// </summary>
    bool AplicarSeNovo(Guid eventId, string comercianteId, DateOnly data, decimal creditos, decimal debitos);
}

public sealed class RepositorioSaldos(NpgsqlDataSource dataSource) : IRepositorioSaldos
{
    public bool AplicarSeNovo(Guid eventId, string comercianteId, DateOnly data, decimal creditos, decimal debitos)
    {
        using var con = dataSource.OpenConnection();
        using var tx = con.BeginTransaction();

        var novo = con.Execute(
            "INSERT INTO evento_processado (event_id, processado_em) VALUES (@eventId, now()) ON CONFLICT DO NOTHING",
            new { eventId }, tx);
        if (novo == 0)
        {
            tx.Commit();
            return false; // já aplicado: não soma de novo
        }

        // Soma atômica no próprio banco (sem carregar, somar e salvar): seguro com vários consumidores ao mesmo tempo.
        con.Execute("""
            INSERT INTO saldo_diario (comerciante_id, data, total_creditos, total_debitos, quantidade_lancamentos, atualizado_em)
            VALUES (@comercianteId, @data::date, @creditos, @debitos, 1, now())
            ON CONFLICT (comerciante_id, data) DO UPDATE SET
                total_creditos = saldo_diario.total_creditos + EXCLUDED.total_creditos,
                total_debitos = saldo_diario.total_debitos + EXCLUDED.total_debitos,
                quantidade_lancamentos = saldo_diario.quantidade_lancamentos + 1,
                atualizado_em = now()
            """,
            new { comercianteId, data = data.ToDateTime(TimeOnly.MinValue), creditos, debitos }, tx);

        tx.Commit();
        return true;
    }
}
