namespace NeuroGuard.Core.Domain;

/// <summary>
/// Estágios do sono no padrão AASM (American Academy of Sleep Medicine).
/// </summary>
public enum SleepStage
{
    /// <summary>Vigília (acordado).</summary>
    Wake = 0,

    /// <summary>N1: sono muito leve, transição entre vigília e sono.</summary>
    N1 = 1,

    /// <summary>N2: sono leve, o estágio mais longo da noite.</summary>
    N2 = 2,

    /// <summary>N3: sono profundo (ondas lentas).</summary>
    N3 = 3,

    /// <summary>Sono REM (movimento rápido dos olhos), fase dos sonhos.</summary>
    Rem = 4,
}

/// <summary>
/// Conversões entre <see cref="SleepStage"/> e o código de texto usado nos arquivos CSV
/// ("W", "N1", "N2", "N3", "R").
/// </summary>
public static class SleepStageExtensions
{
    /// <summary>Todos os estágios, na ordem do enum. Define a ordem das matrizes de confusão.</summary>
    public static IReadOnlyList<SleepStage> All { get; } =
        [SleepStage.Wake, SleepStage.N1, SleepStage.N2, SleepStage.N3, SleepStage.Rem];

    /// <summary>Converte o estágio para o código usado nos arquivos ("W", "N1", "N2", "N3", "R").</summary>
    public static string ToCode(this SleepStage stage) => stage switch
    {
        SleepStage.Wake => "W",
        SleepStage.N1 => "N1",
        SleepStage.N2 => "N2",
        SleepStage.N3 => "N3",
        SleepStage.Rem => "R",
        _ => throw new ArgumentOutOfRangeException(nameof(stage), stage, "Estágio desconhecido."),
    };

    /// <summary>Converte um código de texto em estágio. Lança exceção se o código for inválido.</summary>
    public static SleepStage ParseCode(string code) => code switch
    {
        "W" => SleepStage.Wake,
        "N1" => SleepStage.N1,
        "N2" => SleepStage.N2,
        "N3" => SleepStage.N3,
        "R" => SleepStage.Rem,
        _ => throw new FormatException($"Código de estágio inválido: '{code}'. Esperado W, N1, N2, N3 ou R."),
    };
}
