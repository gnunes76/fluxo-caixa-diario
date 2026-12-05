using System.Text.Json;
using System.Text.Json.Serialization;

namespace FluxoCaixa.Comum;

[JsonConverter(typeof(JsonStringEnumConverter))]
public enum TipoLancamento
{
    Credito,
    Debito
}

/// <summary>
/// Formato único dos eventos na fila (JSON com nomes em camelCase), para publicador e consumidor
/// nunca divergirem na serialização.
/// </summary>
public static class FormatoEventos
{
    public static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web);
}

/// <summary>
/// Principal contrato entre os domínios Lançamentos e Consolidação: um lançamento foi registrado.
/// Versionado: consumidores ignoram campos que não conhecem.
/// </summary>
public sealed record LancamentoRegistrado(
    Guid EventId,
    Guid LancamentoId,
    string ComercianteId,
    TipoLancamento Tipo,
    decimal Valor,
    DateOnly DataCompetencia,
    DateTime OcorridoEmUtc,
    int Versao = 1)
{
    public const string Nome = "LancamentoRegistrado";

    public string ParaJson() => JsonSerializer.Serialize(this, FormatoEventos.Json);

    public static LancamentoRegistrado? DeJson(string json) =>
        JsonSerializer.Deserialize<LancamentoRegistrado>(json, FormatoEventos.Json);
}
