using System.Text.Json;

namespace FluxoCaixa.Comum;

/// <summary>
/// Segundo contrato entre os domínios: o comerciante pediu o reprocessamento de um dia (ADR-0008).
/// Lançamentos reenvia os eventos do dia e publica este pedido; a Consolidação, ao recebê-lo,
/// reconstrói o saldo do dia a partir dos eventos que ela própria registrou.
/// Reconstruir é idempotente por natureza (recalcular duas vezes dá o mesmo resultado).
/// </summary>
public sealed record ReprocessamentoSolicitado(
    Guid EventId,
    string ComercianteId,
    DateOnly Data,
    DateTime OcorridoEmUtc,
    int Versao = 1)
{
    public const string Nome = "ReprocessamentoSolicitado";

    public string ParaJson() => JsonSerializer.Serialize(this, FormatoEventos.Json);

    public static ReprocessamentoSolicitado? DeJson(string json) =>
        JsonSerializer.Deserialize<ReprocessamentoSolicitado>(json, FormatoEventos.Json);
}
