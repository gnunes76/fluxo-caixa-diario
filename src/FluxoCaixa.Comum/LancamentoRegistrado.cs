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
/// Único contrato entre os domínios Lançamentos e Consolidação.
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

    public static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web);

    public string ParaJson() => JsonSerializer.Serialize(this, Json);

    public static LancamentoRegistrado? DeJson(string json) =>
        JsonSerializer.Deserialize<LancamentoRegistrado>(json, Json);
}
