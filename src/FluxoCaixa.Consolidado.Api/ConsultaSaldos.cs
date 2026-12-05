using Dapper;
using Npgsql;

namespace FluxoCaixa.Consolidado.Api;

/// <summary>Formato de saída do saldo do dia na API (o relatório pedido no enunciado).</summary>
public sealed record SaldoDiarioResposta(
    DateOnly Data, decimal TotalCreditos, decimal TotalDebitos, decimal Saldo,
    int QuantidadeLancamentos, DateTime? AtualizadoEm);

/// <summary>
/// Regra da consulta por período: início até fim, no máximo 31 dias (um mês).
/// O limite mantém a leitura pequena e previsível; relatórios mais longos são evolução (docs/05-evolucao.md).
/// </summary>
public static class Periodo
{
    public const int MaximoDeDias = 31;

    public static IReadOnlyList<string> Validar(DateOnly inicio, DateOnly fim)
    {
        if (fim < inicio) return new[] { "O fim do período não pode ser anterior ao início." };
        if (fim.DayNumber - inicio.DayNumber + 1 > MaximoDeDias) return new[] { $"O período pode ter no máximo {MaximoDeDias} dias." };
        return Array.Empty<string>();
    }
}

/// <summary>Porta de leitura do saldo (DIP): os endpoints dependem desta interface, não do PostgreSQL.</summary>
public interface IConsultaSaldos
{
    Task<SaldoDiarioResposta> ObterAsync(string comercianteId, DateOnly data);

    /// <summary>Saldos dos dias com movimento no período, em ordem de data (dias sem lançamento não aparecem).</summary>
    Task<IReadOnlyList<SaldoDiarioResposta>> ListarPeriodoAsync(string comercianteId, DateOnly inicio, DateOnly fim);
}

/// <summary>Linha de saldo_diario como o Dapper a lê; sem linha, o dia ainda não tem lançamentos (saldo zero).</summary>
public sealed class SaldoLinha
{
    public DateOnly Data { get; set; } // no Npgsql 10, a coluna date chega como DateOnly
    public decimal TotalCreditos { get; set; }
    public decimal TotalDebitos { get; set; }
    public int QuantidadeLancamentos { get; set; }
    public DateTime? AtualizadoEm { get; set; }

    public SaldoDiarioResposta ParaResposta(DateOnly data) =>
        new(data, TotalCreditos, TotalDebitos, TotalCreditos - TotalDebitos, QuantidadeLancamentos, AtualizadoEm);
}

/// <summary>
/// Leitura de saldos já calculados pelo consolidador (ADR-0004). Um dia é uma leitura pela chave;
/// um período é um trecho contínuo da mesma chave (comerciante_id, data), sem somar nada na hora.
/// </summary>
public sealed class ConsultaSaldosPostgres(NpgsqlDataSource dataSource) : IConsultaSaldos
{
    private const string Colunas = """
        data AS Data, total_creditos AS TotalCreditos, total_debitos AS TotalDebitos,
        quantidade_lancamentos AS QuantidadeLancamentos, atualizado_em AS AtualizadoEm
        """;

    public async Task<SaldoDiarioResposta> ObterAsync(string comercianteId, DateOnly data)
    {
        await using var conexao = await dataSource.OpenConnectionAsync();
        var linha = await conexao.QuerySingleOrDefaultAsync<SaldoLinha>(
            $"SELECT {Colunas} FROM saldo_diario WHERE comerciante_id = @comercianteId AND data = @data::date",
            new { comercianteId, data = data.ToDateTime(TimeOnly.MinValue) }) ?? new SaldoLinha();
        return linha.ParaResposta(data);
    }

    public async Task<IReadOnlyList<SaldoDiarioResposta>> ListarPeriodoAsync(string comercianteId, DateOnly inicio, DateOnly fim)
    {
        await using var conexao = await dataSource.OpenConnectionAsync();
        var linhas = await conexao.QueryAsync<SaldoLinha>(
            $"""
            SELECT {Colunas} FROM saldo_diario
            WHERE comerciante_id = @comercianteId AND data BETWEEN @inicio::date AND @fim::date
            ORDER BY data
            """,
            new { comercianteId, inicio = inicio.ToDateTime(TimeOnly.MinValue), fim = fim.ToDateTime(TimeOnly.MinValue) });
        return linhas.Select(linha => linha.ParaResposta(linha.Data)).ToList();
    }
}
