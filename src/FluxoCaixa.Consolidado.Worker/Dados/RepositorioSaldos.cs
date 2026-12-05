using Dapper;
using FluxoCaixa.Comum;
using FluxoCaixa.Consolidado.Worker.Dominio;
using Npgsql;

namespace FluxoCaixa.Consolidado.Worker.Dados;

/// <summary>Linha de evento_processado lida na reconstrução: só o que entra na conta do saldo.</summary>
public sealed class EventoAplicadoLinha
{
    public string Tipo { get; set; } = "";
    public decimal Valor { get; set; }
}

/// <summary>
/// Implementação em PostgreSQL da porta de saldos. A tabela evento_processado é, ao mesmo tempo,
/// o controle de idempotência (chave event_id) e o registro de tudo o que entrou no saldo
/// (comerciante, dia, tipo e valor), o que permite reconstruir o saldo sem ler o banco de Lançamentos.
/// </summary>
public sealed class RepositorioSaldos(NpgsqlDataSource dataSource) : IRepositorioSaldos
{
    public bool AplicarSeNovo(LancamentoRegistrado evento, Parcelas parcelas)
    {
        using var conexao = dataSource.OpenConnection();
        using var transacao = conexao.BeginTransaction();
        var data = evento.DataCompetencia.ToDateTime(TimeOnly.MinValue);

        var novo = conexao.Execute("""
            INSERT INTO evento_processado (event_id, comerciante_id, data, tipo, valor, processado_em)
            VALUES (@EventId, @ComercianteId, @data::date, @Tipo, @Valor, now())
            ON CONFLICT DO NOTHING
            """,
            new { evento.EventId, evento.ComercianteId, data, Tipo = evento.Tipo.ToString(), evento.Valor }, transacao);
        if (novo == 0)
        {
            transacao.Commit();
            return false; // já aplicado: não soma de novo
        }

        // Soma atômica no próprio banco (sem carregar, somar e salvar): seguro com vários consumidores ao mesmo tempo.
        conexao.Execute("""
            INSERT INTO saldo_diario (comerciante_id, data, total_creditos, total_debitos, quantidade_lancamentos, atualizado_em)
            VALUES (@ComercianteId, @data::date, @Creditos, @Debitos, 1, now())
            ON CONFLICT (comerciante_id, data) DO UPDATE SET
                total_creditos = saldo_diario.total_creditos + EXCLUDED.total_creditos,
                total_debitos = saldo_diario.total_debitos + EXCLUDED.total_debitos,
                quantidade_lancamentos = saldo_diario.quantidade_lancamentos + 1,
                atualizado_em = now()
            """,
            new { evento.ComercianteId, data, parcelas.Creditos, parcelas.Debitos }, transacao);

        transacao.Commit();
        return true;
    }

    public TotaisDoDia ReconstruirDia(string comercianteId, DateOnly data)
    {
        using var conexao = dataSource.OpenConnection();
        using var transacao = conexao.BeginTransaction();
        var dia = data.ToDateTime(TimeOnly.MinValue);

        // 1. Trava a linha do saldo ANTES de ler os eventos. Quem estiver aplicando um evento deste dia
        //    termina antes (e o evento entra na leitura) ou espera esta transação (e soma por cima do valor novo).
        //    Sem a trava, um evento aplicado entre a leitura e a gravação seria apagado do saldo.
        conexao.Execute("""
            INSERT INTO saldo_diario (comerciante_id, data, atualizado_em)
            VALUES (@comercianteId, @dia::date, now())
            ON CONFLICT (comerciante_id, data) DO UPDATE SET atualizado_em = now()
            """, new { comercianteId, dia }, transacao);

        // 2. Lê tudo o que já foi aplicado no dia e recalcula com a regra do domínio.
        var eventos = conexao.Query<EventoAplicadoLinha>(
            "SELECT tipo AS Tipo, valor AS Valor FROM evento_processado WHERE comerciante_id = @comercianteId AND data = @dia::date",
            new { comercianteId, dia }, transacao);
        var totais = CalculoSaldo.Totais(eventos.Select(evento => (Enum.Parse<TipoLancamento>(evento.Tipo), evento.Valor)));

        // 3. Substitui o saldo guardado pelo recalculado.
        conexao.Execute("""
            UPDATE saldo_diario
            SET total_creditos = @Creditos, total_debitos = @Debitos, quantidade_lancamentos = @Quantidade, atualizado_em = now()
            WHERE comerciante_id = @comercianteId AND data = @dia::date
            """, new { totais.Creditos, totais.Debitos, totais.Quantidade, comercianteId, dia }, transacao);

        transacao.Commit();
        return totais;
    }
}
