using NeuroGuard.Core.Domain;
using NeuroGuard.Core.Evaluation;

namespace NeuroGuard.Tests;

public class ConfusionMatrixTests
{
    /// <summary>
    /// Exemplo pequeno, calculado à mão (só Wake e N1 aparecem):
    ///                previsto W   previsto N1
    ///   verdadeiro W      20            5
    ///   verdadeiro N1     10           15
    /// </summary>
    private static ConfusionMatrix BuildExample()
    {
        var matrix = new ConfusionMatrix();
        matrix.Add(SleepStage.Wake, SleepStage.Wake, 20);
        matrix.Add(SleepStage.Wake, SleepStage.N1, 5);
        matrix.Add(SleepStage.N1, SleepStage.Wake, 10);
        matrix.Add(SleepStage.N1, SleepStage.N1, 15);
        return matrix;
    }

    [Fact]
    public void Accuracy_IsCorrectOverTotal()
    {
        // (20 + 15) / 50 = 0,70
        Assert.Equal(0.70, BuildExample().Accuracy, precision: 9);
    }

    [Fact]
    public void RecallAndPrecision_MatchHandCalculation()
    {
        ConfusionMatrix m = BuildExample();

        Assert.Equal(20.0 / 25, m.Recall(SleepStage.Wake), precision: 9);    // 0,80
        Assert.Equal(20.0 / 30, m.Precision(SleepStage.Wake), precision: 9); // 0,667
        Assert.Equal(15.0 / 25, m.Recall(SleepStage.N1), precision: 9);      // 0,60
        Assert.Equal(15.0 / 20, m.Precision(SleepStage.N1), precision: 9);   // 0,75
    }

    [Fact]
    public void F1_AndMacroF1_MatchHandCalculation()
    {
        ConfusionMatrix m = BuildExample();

        // F1(W)  = 2 * 0,6667 * 0,80 / (0,6667 + 0,80) = 0,7273
        // F1(N1) = 2 * 0,75   * 0,60 / (0,75   + 0,60) = 0,6667
        Assert.Equal(0.72727, m.F1(SleepStage.Wake), precision: 4);
        Assert.Equal(0.66667, m.F1(SleepStage.N1), precision: 4);

        // O macro-F1 só considera estágios presentes nos dados (aqui, W e N1): (0,7273 + 0,6667) / 2.
        Assert.Equal(0.69697, m.MacroF1, precision: 4);
    }

    [Fact]
    public void Kappa_MatchesHandCalculation()
    {
        // Concordância observada = 0,70.
        // Esperada ao acaso = (25 * 30 + 25 * 20) / 50² = 0,50.
        // Kappa = (0,70 - 0,50) / (1 - 0,50) = 0,40.
        Assert.Equal(0.40, BuildExample().CohenKappa, precision: 9);
    }

    [Fact]
    public void Kappa_IsZero_WhenSystemIsNoBetterThanChance()
    {
        // O sistema sempre responde "Wake", mesmo com metade das épocas sendo N1.
        var matrix = new ConfusionMatrix();
        matrix.Add(SleepStage.Wake, SleepStage.Wake, 10);
        matrix.Add(SleepStage.N1, SleepStage.Wake, 10);

        Assert.Equal(0.0, matrix.CohenKappa, precision: 9);
        // A acurácia, porém, parece razoável (50%): por isso usamos o kappa.
        Assert.Equal(0.5, matrix.Accuracy, precision: 9);
    }

    [Fact]
    public void PerfectClassifier_HasKappaOne()
    {
        var matrix = new ConfusionMatrix();
        foreach (SleepStage stage in SleepStageExtensions.All)
        {
            matrix.Add(stage, stage, 7);
        }

        Assert.Equal(1.0, matrix.Accuracy, precision: 9);
        Assert.Equal(1.0, matrix.CohenKappa, precision: 9);
        Assert.Equal(1.0, matrix.MacroF1, precision: 9);
    }

    [Fact]
    public void EmptyMatrix_ReturnsZeros_WithoutNaN()
    {
        var matrix = new ConfusionMatrix();

        Assert.Equal(0, matrix.Total);
        Assert.Equal(0.0, matrix.Accuracy);
        Assert.Equal(0.0, matrix.CohenKappa);
        Assert.Equal(0.0, matrix.MacroF1);
        Assert.Equal(0.0, matrix.Recall(SleepStage.N3));
    }

    [Fact]
    public void AddMatrix_MergesCounts()
    {
        ConfusionMatrix total = BuildExample();
        total.Add(BuildExample());

        Assert.Equal(100, total.Total);
        Assert.Equal(40, total.Count(SleepStage.Wake, SleepStage.Wake));
    }

    [Fact]
    public void Report_CopiesMetricsAndKeepsStageOrder()
    {
        ClassificationReport report = ClassificationReport.From(BuildExample());

        Assert.Equal(50, report.Epochs);
        Assert.Equal(0.70, report.Accuracy, precision: 9);
        Assert.Equal(0.40, report.Kappa, precision: 9);
        Assert.Equal(["W", "N1", "N2", "N3", "R"], report.Stages.Select(s => s.Stage));
        Assert.Equal(25, report.Stages[0].Support);
        Assert.Equal(20, report.Matrix[0][0]);
        Assert.Equal(15, report.Matrix[1][1]);
    }
}
