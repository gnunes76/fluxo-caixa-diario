using Dapper;
using Npgsql;

namespace FluxoCaixa.Consolidado.Api;

/// <summary>Formato de saída do saldo do dia na API (o relatório pedido no enunciado).</summary>
public sealed record SaldoDiarioResposta(
    DateOnly Data, decimal TotalCreditos, decimal TotalDebitos, decimal Saldo,
    int QuantidadeLancamentos, DateTime? AtualizadoEm);

/// <summary>Porta de leitura do saldo (DIP): o endpoint depende desta interface, não do PostgreSQL.</summary>
public interface IConsultaSaldos
{
    Task<SaldoDiarioResposta> ObterAsync(string comercianteId, DateOnly data);
}

/// <summary>Linha de saldo_diario como o Dapper a lê; sem linha, o dia ainda não tem lançamentos (saldo zero).</summary>
public sealed class SaldoLinha
{
    public decimal TotalCreditos { get; set; }
    public decimal TotalDebitos { get; set; }
    public int QuantidadeLancamentos { get; set; }
    public DateTime? AtualizadoEm { get; set; }
}

/// <summary>Leitura O(1) de um saldo já calculado pelo consolidador (ADR-0004).</summary>
public sealed class ConsultaSaldosPostgres(NpgsqlDataSource dataSource) : IConsultaSaldos
{
    public async Task<SaldoDiarioResposta> ObterAsync(string comercianteId, DateOnly data)
    {
        await using var conexao = await dataSource.OpenConnectionAsync();
        var linha = await conexao.QuerySingleOrDefaultAsync<SaldoLinha>("""
            SELECT total_creditos AS TotalCreditos, total_debitos AS TotalDebitos,
                   quantidade_lancamentos AS QuantidadeLancamentos, atualizado_em AS AtualizadoEm
            FROM saldo_diario
            WHERE comerciante_id = @comercianteId AND data = @data::date
            """, new { comercianteId, data = data.ToDateTime(TimeOnly.MinValue) }) ?? new SaldoLinha();

        return new SaldoDiarioResposta(data, linha.TotalCreditos, linha.TotalDebitos,
            linha.TotalCreditos - linha.TotalDebitos, linha.QuantidadeLancamentos, linha.AtualizadoEm);
    }
}
