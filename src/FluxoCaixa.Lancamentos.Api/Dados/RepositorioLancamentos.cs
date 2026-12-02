using Dapper;
using FluxoCaixa.Comum;
using FluxoCaixa.Lancamentos.Api.Dominio;
using Npgsql;

namespace FluxoCaixa.Lancamentos.Api.Dados;

public sealed class LancamentoLinha
{
    public Guid Id { get; set; }
    public string Tipo { get; set; } = "";
    public decimal Valor { get; set; }
    public DateTime DataCompetencia { get; set; }
    public string? Descricao { get; set; }
    public DateTime CriadoEm { get; set; }

    public object ParaResposta() => new
    {
        Id, Tipo, Valor,
        DataCompetencia = DateOnly.FromDateTime(DataCompetencia),
        Descricao, CriadoEm
    };
}

public sealed class RepositorioLancamentos(NpgsqlDataSource dataSource)
{
    /// <summary>Padrão Outbox: lançamento e evento na MESMA transação (ADR-0002).</summary>
    public async Task GravarAsync(Lancamento l, LancamentoRegistrado evento)
    {
        await using var con = await dataSource.OpenConnectionAsync();
        await using var tx = await con.BeginTransactionAsync();

        await con.ExecuteAsync("""
            INSERT INTO lancamento (id, comerciante_id, tipo, valor, data_competencia, descricao, criado_em)
            VALUES (@Id, @ComercianteId, @Tipo, @Valor, @DataCompetencia::date, @Descricao, @CriadoEm)
            """,
            new
            {
                l.Id, l.ComercianteId, Tipo = l.Tipo.ToString(), l.Valor,
                DataCompetencia = l.DataCompetencia.ToDateTime(TimeOnly.MinValue),
                l.Descricao, CriadoEm = l.CriadoEmUtc
            }, tx);

        await con.ExecuteAsync("""
            INSERT INTO outbox (event_id, tipo_evento, payload, criado_em)
            VALUES (@EventId, @TipoEvento, @Payload::jsonb, @CriadoEm)
            """,
            new { evento.EventId, TipoEvento = LancamentoRegistrado.Nome, Payload = evento.ParaJson(), CriadoEm = l.CriadoEmUtc },
            tx);

        await tx.CommitAsync();
    }

    private const string Colunas =
        "id AS Id, tipo AS Tipo, valor AS Valor, data_competencia AS DataCompetencia, descricao AS Descricao, criado_em AS CriadoEm";

    public async Task<LancamentoLinha?> ObterAsync(string comercianteId, Guid id)
    {
        await using var con = await dataSource.OpenConnectionAsync();
        return await con.QuerySingleOrDefaultAsync<LancamentoLinha>(
            $"SELECT {Colunas} FROM lancamento WHERE id = @id AND comerciante_id = @comercianteId",
            new { id, comercianteId });
    }

    public async Task<IEnumerable<LancamentoLinha>> ListarDoDiaAsync(string comercianteId, DateOnly data)
    {
        await using var con = await dataSource.OpenConnectionAsync();
        return await con.QueryAsync<LancamentoLinha>(
            $"SELECT {Colunas} FROM lancamento WHERE comerciante_id = @comercianteId AND data_competencia = @data::date ORDER BY criado_em",
            new { comercianteId, data = data.ToDateTime(TimeOnly.MinValue) });
    }
}
