using Dapper;
using FluxoCaixa.Comum;
using FluxoCaixa.Lancamentos.Api.Dominio;
using Npgsql;

namespace FluxoCaixa.Lancamentos.Api.Dados;

/// <summary>
/// Linha da tabela lancamento como o Dapper a lê. Existe para o domínio não precisar de setters públicos:
/// a conversão para a entidade acontece em um único lugar (ParaDominio).
/// </summary>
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

/// <summary>Implementação em PostgreSQL da porta do domínio (SQL escrito à mão com Dapper, ADR-0005).</summary>
public sealed class RepositorioLancamentos(NpgsqlDataSource dataSource) : IRepositorioLancamentos
{
    private const string IndiceEstornoUnico = "ux_lancamento_estorno_de";

    /// <summary>Padrão Outbox: lançamento e evento na MESMA transação (ADR-0002).</summary>
    public async Task<bool> TentarGravarAsync(Lancamento lancamento, LancamentoRegistrado evento)
    {
        await using var conexao = await dataSource.OpenConnectionAsync();
        await using var transacao = await conexao.BeginTransactionAsync();

        try
        {
            await conexao.ExecuteAsync("""
                INSERT INTO lancamento (id, comerciante_id, tipo, valor, data_competencia, descricao, criado_em, estorno_de)
                VALUES (@Id, @ComercianteId, @Tipo, @Valor, @DataCompetencia::date, @Descricao, @CriadoEm, @EstornoDe)
                """,
                new
                {
                    lancamento.Id, lancamento.ComercianteId, Tipo = lancamento.Tipo.ToString(), Valor = lancamento.Valor.Montante,
                    DataCompetencia = lancamento.DataCompetencia.ToDateTime(TimeOnly.MinValue),
                    lancamento.Descricao, CriadoEm = lancamento.CriadoEmUtc, lancamento.EstornoDe
                }, transacao);
        }
        catch (PostgresException erro) when (erro.SqlState == PostgresErrorCodes.UniqueViolation && erro.ConstraintName == IndiceEstornoUnico)
        {
            return false; // outro pedido estornou o mesmo lançamento ao mesmo tempo
        }

        await GravarNoOutboxAsync(conexao, transacao, evento.EventId, LancamentoRegistrado.Nome, evento.ParaJson(), lancamento.CriadoEmUtc);
        await transacao.CommitAsync();
        return true;
    }

    /// <summary>
    /// Reenvio a partir do outbox, que guarda cada evento emitido com o seu eventId original:
    /// reenviar com o mesmo id é o que permite à Consolidação ignorar o que já aplicou (ADR-0003 e ADR-0008).
    /// </summary>
    public async Task<int> SolicitarReprocessamentoAsync(ReprocessamentoSolicitado pedido)
    {
        await using var conexao = await dataSource.OpenConnectionAsync();
        await using var transacao = await conexao.BeginTransactionAsync();

        var reenviados = await conexao.ExecuteAsync("""
            UPDATE outbox SET publicado_em = NULL
            WHERE tipo_evento = @TipoEvento
              AND publicado_em IS NOT NULL
              AND payload->>'comercianteId' = @ComercianteId
              AND payload->>'dataCompetencia' = @Data
            """,
            new { TipoEvento = LancamentoRegistrado.Nome, pedido.ComercianteId, Data = pedido.Data.ToString("yyyy-MM-dd") },
            transacao);

        await GravarNoOutboxAsync(conexao, transacao, pedido.EventId, ReprocessamentoSolicitado.Nome, pedido.ParaJson(), pedido.OcorridoEmUtc);
        await transacao.CommitAsync();
        return reenviados;
    }

    private static Task GravarNoOutboxAsync(NpgsqlConnection conexao, NpgsqlTransaction transacao,
        Guid eventId, string tipoEvento, string payload, DateTime criadoEmUtc) =>
        conexao.ExecuteAsync("""
            INSERT INTO outbox (event_id, tipo_evento, payload, criado_em)
            VALUES (@EventId, @TipoEvento, @Payload::jsonb, @CriadoEm)
            """,
            new { EventId = eventId, TipoEvento = tipoEvento, Payload = payload, CriadoEm = criadoEmUtc }, transacao);

    private const string Colunas = """
        id AS Id, comerciante_id AS ComercianteId, tipo AS Tipo, valor AS Valor, data_competencia AS DataCompetencia,
        descricao AS Descricao, criado_em AS CriadoEm, estorno_de AS EstornoDe
        """;

    public async Task<Lancamento?> ObterAsync(string comercianteId, Guid id)
    {
        await using var conexao = await dataSource.OpenConnectionAsync();
        var linha = await conexao.QuerySingleOrDefaultAsync<LancamentoLinha>(
            $"SELECT {Colunas} FROM lancamento WHERE id = @id AND comerciante_id = @comercianteId",
            new { id, comercianteId });
        return linha?.ParaDominio();
    }

    public async Task<IReadOnlyList<Lancamento>> ListarDoDiaAsync(string comercianteId, DateOnly data)
    {
        await using var conexao = await dataSource.OpenConnectionAsync();
        var linhas = await conexao.QueryAsync<LancamentoLinha>(
            $"SELECT {Colunas} FROM lancamento WHERE comerciante_id = @comercianteId AND data_competencia = @data::date ORDER BY criado_em",
            new { comercianteId, data = data.ToDateTime(TimeOnly.MinValue) });
        return linhas.Select(linha => linha.ParaDominio()).ToList();
    }

    public async Task<bool> ExisteEstornoAsync(Guid lancamentoId)
    {
        await using var conexao = await dataSource.OpenConnectionAsync();
        return await conexao.ExecuteScalarAsync<bool>(
            "SELECT EXISTS (SELECT 1 FROM lancamento WHERE estorno_de = @lancamentoId)", new { lancamentoId });
    }
}
