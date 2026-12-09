using NeuroGuard.Core.Domain;

namespace NeuroGuard.Core.Evaluation;

/// <summary>Métricas de um estágio.</summary>
/// <param name="Stage">Código do estágio ("W", "N1", "N2", "N3", "R").</param>
/// <param name="Support">Quantas épocas realmente pertencem ao estágio.</param>
/// <param name="Precision">Das previstas como este estágio, quantas estavam certas.</param>
/// <param name="Recall">Das épocas deste estágio, quantas foram encontradas.</param>
/// <param name="F1">Média harmônica entre precisão e revocação.</param>
public sealed record StageMetrics(string Stage, long Support, double Precision, double Recall, double F1);

/// <summary>
/// Resumo completo de uma avaliação, pronto para virar JSON (API) ou texto (relatório).
/// </summary>
/// <param name="Epochs">Total de épocas avaliadas.</param>
/// <param name="Accuracy">Fração de acertos (0 a 1).</param>
/// <param name="Kappa">Kappa de Cohen.</param>
/// <param name="MacroF1">F1 médio dos estágios.</param>
/// <param name="Stages">Métricas por estágio, na ordem W, N1, N2, N3, R.</param>
/// <param name="Matrix">Matriz de confusão (linhas = verdadeiro, colunas = previsto), na mesma ordem.</param>
public sealed record ClassificationReport(
    long Epochs,
    double Accuracy,
    double Kappa,
    double MacroF1,
    IReadOnlyList<StageMetrics> Stages,
    long[][] Matrix)
{
    /// <summary>Gera o relatório a partir de uma matriz de confusão.</summary>
    public static ClassificationReport From(ConfusionMatrix matrix)
    {
        ArgumentNullException.ThrowIfNull(matrix);

        var stages = SleepStageExtensions.All
            .Select(stage => new StageMetrics(
                stage.ToCode(),
                matrix.Support(stage),
                matrix.Precision(stage),
                matrix.Recall(stage),
                matrix.F1(stage)))
            .ToList();

        return new ClassificationReport(
            matrix.Total,
            matrix.Accuracy,
            matrix.CohenKappa,
            matrix.MacroF1,
            stages,
            matrix.ToArray());
    }
}
