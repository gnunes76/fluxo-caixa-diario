namespace FluxoCaixa.Lancamentos.Api.Aplicacao;

/// <summary>
/// Relógio com o fuso do comerciante (ADR-0009). Instantes continuam sempre em UTC (GetUtcNow);
/// o fuso só responde "que dia é hoje para esta loja?" (GetLocalNow), porque o dia do caixa
/// termina à meia-noite local, e não à meia-noite de Greenwich.
/// </summary>
public sealed class RelogioDoComerciante(TimeZoneInfo fuso) : TimeProvider
{
    public override TimeZoneInfo LocalTimeZone => fuso;
}
