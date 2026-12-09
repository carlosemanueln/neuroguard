using NeuroGuard.Core.Classification;
using NeuroGuard.Core.Domain;
using NeuroGuard.Core.Evaluation;

namespace NeuroGuard.Tests;

public class ClassifierEvaluatorTests
{
    [Fact]
    public void Evaluate_CountsEveryEpochAndMatchesManualCount()
    {
        // Duas "nuvens" bem separadas: característica 0 alta = Wake; característica 1 alta = N1.
        var classifier = new LdaClassifier(LdaTrainer.Train(Training()));

        var test = new List<LabeledFeatures>
        {
            new([4, 0, 0, 0, 0], SleepStage.Wake),   // acerto
            new([4, 0, 0, 0, 0], SleepStage.Wake),   // acerto
            new([0, 4, 0, 0, 0], SleepStage.Wake),   // erro: é N1 de fato, mas rotulado Wake
            new([0, 4, 0, 0, 0], SleepStage.N1),     // acerto
        };

        ConfusionMatrix matrix = ClassifierEvaluator.Evaluate(classifier, test);

        Assert.Equal(4, matrix.Total);
        Assert.Equal(2, matrix.Count(SleepStage.Wake, SleepStage.Wake));
        Assert.Equal(1, matrix.Count(SleepStage.Wake, SleepStage.N1));
        Assert.Equal(1, matrix.Count(SleepStage.N1, SleepStage.N1));
        Assert.Equal(0.75, matrix.Accuracy, precision: 9);
    }

    /// <summary>Treino mínimo: 5 estágios, cada um com a característica de mesmo índice "ligada".</summary>
    private static List<LabeledFeatures> Training()
    {
        var random = new Random(1);
        var samples = new List<LabeledFeatures>();
        foreach (SleepStage stage in SleepStageExtensions.All)
        {
            for (int i = 0; i < 30; i++)
            {
                var features = new double[5];
                for (int f = 0; f < 5; f++)
                {
                    features[f] = (f == (int)stage ? 4.0 : 0.0) + 0.3 * (random.NextDouble() - 0.5);
                }
                samples.Add(new LabeledFeatures(features, stage));
            }
        }
        return samples;
    }
}
