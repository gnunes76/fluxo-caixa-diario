using Dapper;
using FluxoCaixa.Comum;
using FluxoCaixa.Lancamentos.Api.Dominio;
using Npgsql;

namespace FluxoCaixa.Lancamentos.Api.Dados;

/// <summary>Porta de persistência do domínio (DIP): o serviço depende desta interface, não do PostgreSQL.</summary>
public interface IRepositorioLancamentos
{
    /// <summary>Grava o lançamento e o evento (outbox) na mesma transação. Retorna false se o lançamento já tiver sido estornado.</summary>
    Task<bool> TentarGravarAsync(Lancamento lancamento, LancamentoRegistrado evento);
    Task<Lancamento?> ObterAsync(string comercianteId, Guid id);
    Task<IReadOnlyList<Lancamento>> ListarDoDiaAsync(string comercianteId, DateOnly data);
    Task<bool> ExisteEstornoAsync(Guid lancamentoId);
}

public sealed class LancamentoLinha
{
    public Guid Id { get; set; }
    public string ComercianteId { get; set; } = "";
    public string Tipo { get; set; } = "";
    public decimal Valor { get; set; }
    public DateOnly DataCompetencia { get; set; } // no Npgsql 10, a coluna date chega como DateOnly
    public string? Descricao { get; set; }
    public DateTime CriadoEm { get; set; }
    public Guid? EstornoDe { get; set; }

    public Lancamento ParaDominio() => new(
        Id, ComercianteId, Enum.Parse<TipoLancamento>(Tipo), Dinheiro.Reconstituir(Valor),
        DataCompetencia, Descricao, DateTime.SpecifyKind(CriadoEm, DateTimeKind.Utc), EstornoDe);
}

public sealed class RepositorioLancamentos(NpgsqlDataSource dataSource) : IRepositorioLancamentos
{
    private const string IndiceEstornoUnico = "ux_lancamento_estorno_de";

    /// <summary>Padrão Outbox: lançamento e evento na MESMA transação (ADR-0002).</summary>
    public async Task<bool> TentarGravarAsync(Lancamento l, LancamentoRegistrado evento)
    {
        await using var con = await dataSource.OpenConnectionAsync();
        await using var tx = await con.BeginTransactionAsync();

        try
        {
            await con.ExecuteAsync("""
                INSERT INTO lancamento (id, comerciante_id, tipo, valor, data_competencia, descricao, criado_em, estorno_de)
                VALUES (@Id, @ComercianteId, @Tipo, @Valor, @DataCompetencia::date, @Descricao, @CriadoEm, @EstornoDe)
                """,
                new
                {
                    l.Id, l.ComercianteId, Tipo = l.Tipo.ToString(), Valor = l.Valor.Montante,
                    DataCompetencia = l.DataCompetencia.ToDateTime(TimeOnly.MinValue),
                    l.Descricao, CriadoEm = l.CriadoEmUtc, l.EstornoDe
                }, tx);
        }
        catch (PostgresException ex) when (ex.SqlState == PostgresErrorCodes.UniqueViolation && ex.ConstraintName == IndiceEstornoUnico)
        {
            return false; // outro pedido estornou o mesmo lançamento ao mesmo tempo
        }

        await con.ExecuteAsync("""
            INSERT INTO outbox (event_id, tipo_evento, payload, criado_em)
            VALUES (@EventId, @TipoEvento, @Payload::jsonb, @CriadoEm)
            """,
            new { evento.EventId, TipoEvento = LancamentoRegistrado.Nome, Payload = evento.ParaJson(), CriadoEm = l.CriadoEmUtc },
            tx);

        await tx.CommitAsync();
        return true;
    }

    private const string Colunas = """
        id AS Id, comerciante_id AS ComercianteId, tipo AS Tipo, valor AS Valor, data_competencia AS DataCompetencia,
        descricao AS Descricao, criado_em AS CriadoEm, estorno_de AS EstornoDe
        """;

    public async Task<Lancamento?> ObterAsync(string comercianteId, Guid id)
    {
        await using var con = await dataSource.OpenConnectionAsync();
        var linha = await con.QuerySingleOrDefaultAsync<LancamentoLinha>(
            $"SELECT {Colunas} FROM lancamento WHERE id = @id AND comerciante_id = @comercianteId",
            new { id, comercianteId });
        return linha?.ParaDominio();
    }

    public async Task<IReadOnlyList<Lancamento>> ListarDoDiaAsync(string comercianteId, DateOnly data)
    {
        await using var con = await dataSource.OpenConnectionAsync();
        var linhas = await con.QueryAsync<LancamentoLinha>(
            $"SELECT {Colunas} FROM lancamento WHERE comerciante_id = @comercianteId AND data_competencia = @data::date ORDER BY criado_em",
            new { comercianteId, data = data.ToDateTime(TimeOnly.MinValue) });
        return linhas.Select(l => l.ParaDominio()).ToList();
    }

    public async Task<bool> ExisteEstornoAsync(Guid lancamentoId)
    {
        await using var con = await dataSource.OpenConnectionAsync();
        return await con.ExecuteScalarAsync<bool>(
            "SELECT EXISTS (SELECT 1 FROM lancamento WHERE estorno_de = @lancamentoId)", new { lancamentoId });
    }
}
