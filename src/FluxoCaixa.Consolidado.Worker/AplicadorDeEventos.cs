using Dapper;
using FluxoCaixa.Comum;
using FluxoCaixa.Consolidado.Worker.Dominio;
using Npgsql;

namespace FluxoCaixa.Consolidado.Worker;

/// <summary>Porta de persistência da consolidação (DIP): o consumidor depende desta interface, não do PostgreSQL.</summary>
public interface IAplicadorDeEventos
{
    /// <returns>true se aplicou; false se o evento já tinha sido processado (reentrega).</returns>
    bool Aplicar(LancamentoRegistrado evento);
}

/// <summary>Aplica um evento no saldo do dia, de forma idempotente (ADR-0003).</summary>
public sealed class AplicadorDeEventos(NpgsqlDataSource dataSource) : IAplicadorDeEventos
{
    public bool Aplicar(LancamentoRegistrado e)
    {
        using var con = dataSource.OpenConnection();
        using var tx = con.BeginTransaction();

        var novo = con.Execute(
            "INSERT INTO evento_processado (event_id, processado_em) VALUES (@EventId, now()) ON CONFLICT DO NOTHING",
            new { e.EventId }, tx);
        if (novo == 0)
        {
            tx.Commit();
            return false; // já aplicado: não soma de novo
        }

        var (creditos, debitos) = CalculoSaldo.Parcelas(e.Tipo, e.Valor);
        con.Execute("""
            INSERT INTO saldo_diario (comerciante_id, data, total_creditos, total_debitos, quantidade_lancamentos, atualizado_em)
            VALUES (@ComercianteId, @Data::date, @Creditos, @Debitos, 1, now())
            ON CONFLICT (comerciante_id, data) DO UPDATE SET
                total_creditos = saldo_diario.total_creditos + EXCLUDED.total_creditos,
                total_debitos = saldo_diario.total_debitos + EXCLUDED.total_debitos,
                quantidade_lancamentos = saldo_diario.quantidade_lancamentos + 1,
                atualizado_em = now()
            """,
            new
            {
                e.ComercianteId,
                Data = e.DataCompetencia.ToDateTime(TimeOnly.MinValue),
                Creditos = creditos,
                Debitos = debitos
            }, tx);

        tx.Commit();
        return true;
    }
}
