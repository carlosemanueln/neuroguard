namespace NeuroGuard.Core.Signal;

/// <summary>
/// Uma faixa de frequência do EEG, no intervalo semiaberto [LowHz, HighHz).
/// </summary>
/// <param name="Name">Nome da banda (ex.: "Delta").</param>
/// <param name="LowHz">Limite inferior, incluído.</param>
/// <param name="HighHz">Limite superior, excluído.</param>
public sealed record FrequencyBand(string Name, double LowHz, double HighHz);

/// <summary>
/// As bandas do EEG usadas pelo NeuroGuard.
/// </summary>
/// <remarks>
/// As bandas são contíguas e juntas cobrem de 0,5 a 30 Hz. Isso garante que a soma das
/// potências relativas seja sempre 1. Abaixo de 0,5 Hz há deriva do eletrodo, e acima de
/// 30 Hz há muito ruído muscular; ambas as faixas ficam fora da análise.
/// </remarks>
public static class EegBands
{
    /// <summary>Delta (0,5–4 Hz): ondas lentas, dominam o sono profundo (N3).</summary>
    public static FrequencyBand Delta { get; } = new("Delta", 0.5, 4.0);

    /// <summary>Theta (4–8 Hz): sonolência e sono leve (N1, REM).</summary>
    public static FrequencyBand Theta { get; } = new("Theta", 4.0, 8.0);

    /// <summary>Alfa (8–12 Hz): relaxamento com olhos fechados, típico da vigília calma.</summary>
    public static FrequencyBand Alpha { get; } = new("Alpha", 8.0, 12.0);

    /// <summary>Sigma (12–15 Hz): fusos do sono, marca do estágio N2.</summary>
    public static FrequencyBand Sigma { get; } = new("Sigma", 12.0, 15.0);

    /// <summary>Beta (15–30 Hz): atividade rápida, alerta e concentração.</summary>
    public static FrequencyBand Beta { get; } = new("Beta", 15.0, 30.0);

    /// <summary>Todas as bandas, da mais lenta para a mais rápida. Esta ordem é usada em todo o projeto.</summary>
    public static IReadOnlyList<FrequencyBand> All { get; } = [Delta, Theta, Alpha, Sigma, Beta];

    /// <summary>Limite inferior da faixa analisada, em Hz.</summary>
    public const double AnalysisLowHz = 0.5;

    /// <summary>Limite superior da faixa analisada, em Hz (excluído).</summary>
    public const double AnalysisHighHz = 30.0;
}
