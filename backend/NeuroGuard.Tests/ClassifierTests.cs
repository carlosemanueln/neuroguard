using NeuroGuard.Core.Classification;
using NeuroGuard.Core.Domain;
using NeuroGuard.Core.Signal;

namespace NeuroGuard.Tests;

public class FeatureExtractorTests
{
    [Fact]
    public void Extract_ReturnsLog10OfRelativePowers()
    {
        var powers = new BandPowers(Delta: 0.1, Theta: 0.01, Alpha: 0.001, Sigma: 0.5, Beta: 0.389, TotalPower: 100);

        double[] features = FeatureExtractor.Extract(powers);

        Assert.Equal(-1.0, features[0], precision: 9);
        Assert.Equal(-2.0, features[1], precision: 9);
        Assert.Equal(-3.0, features[2], precision: 9);
        Assert.Equal(FeatureExtractor.FeatureCount, features.Length);
    }

    [Fact]
    public void Extract_NeverReturnsInfinity_WhenAPowerIsZero()
    {
        var powers = new BandPowers(1, 0, 0, 0, 0, TotalPower: 10);

        double[] features = FeatureExtractor.Extract(powers);

        Assert.All(features, value => Assert.True(double.IsFinite(value)));
        Assert.Equal(-6.0, features[1], precision: 9); // piso de 1e-6
    }
}

public class LdaTests
{
    private const int FeatureCount = 5;

    /// <summary>
    /// Gera amostras sintéticas: cada estágio é uma nuvem em torno de um centro próprio.
    /// O estágio k tem a característica k "ligada" (valor 4), as demais em 0, mais ruído.
    /// </summary>
    private static List<LabeledFeatures> MakeClusters(int samplesPerStage, double noise = 0.5, int seed = 7)
    {
        var random = new Random(seed);
        var samples = new List<LabeledFeatures>();
        foreach (SleepStage stage in SleepStageExtensions.All)
        {
            for (int i = 0; i < samplesPerStage; i++)
            {
                var features = new double[FeatureCount];
                for (int f = 0; f < FeatureCount; f++)
                {
                    double center = f == (int)stage ? 4.0 : 0.0;
                    features[f] = center + noise * NextGaussian(random);
                }
                samples.Add(new LabeledFeatures(features, stage));
            }
        }
        return samples;
    }

    /// <summary>Número aleatório com distribuição normal (transformação de Box-Muller).</summary>
    private static double NextGaussian(Random random)
    {
        double u1 = 1.0 - random.NextDouble();
        double u2 = random.NextDouble();
        return Math.Sqrt(-2.0 * Math.Log(u1)) * Math.Cos(2.0 * Math.PI * u2);
    }

    [Fact]
    public void Train_SeparableClusters_ClassifiesAlmostPerfectly()
    {
        List<LabeledFeatures> samples = MakeClusters(200);
        var classifier = new LdaClassifier(LdaTrainer.Train(samples));

        int correct = samples.Count(s => classifier.ClassifyFeatures(s.Features).Stage == s.Stage);

        Assert.True((double)correct / samples.Count > 0.99, $"Acertos: {correct}/{samples.Count}");
    }

    [Fact]
    public void Classify_ProbabilitiesSumToOne_AndChosenStageIsTheMostLikely()
    {
        var classifier = new LdaClassifier(LdaTrainer.Train(MakeClusters(100)));

        StagePrediction prediction = classifier.ClassifyFeatures([0.1, 3.8, 0.2, -0.1, 0.0]);

        Assert.Equal(1.0, prediction.Probabilities.Values.Sum(), precision: 9);
        Assert.Equal(SleepStage.N1, prediction.Stage); // característica 1 "ligada" = estágio N1
        Assert.Equal(prediction.Probabilities.Values.Max(), prediction.Confidence, precision: 12);
    }

    [Fact]
    public void ModelJson_RoundTrip_KeepsPredictionsIdentical()
    {
        List<LabeledFeatures> samples = MakeClusters(50);
        LdaModel original = LdaTrainer.Train(samples, description: "teste");

        LdaModel restored = LdaModel.FromJson(original.ToJson());

        Assert.Equal("teste", restored.Description);
        Assert.Equal(original.TrainingSamples, restored.TrainingSamples);
        var a = new LdaClassifier(original);
        var b = new LdaClassifier(restored);
        foreach (LabeledFeatures sample in samples)
        {
            Assert.Equal(a.ClassifyFeatures(sample.Features).Stage, b.ClassifyFeatures(sample.Features).Stage);
        }
    }

    [Fact]
    public void Priors_ShiftBiasesByLogOfClassFrequency()
    {
        // Estágio Wake com 4x mais amostras que os demais.
        List<LabeledFeatures> samples = MakeClusters(50);
        samples.AddRange(MakeClusters(150, seed: 99).Where(s => s.Stage == SleepStage.Wake));

        LdaModel uniform = LdaTrainer.Train(samples, uniformPriors: true);
        LdaModel empirical = LdaTrainer.Train(samples, uniformPriors: false);

        // A diferença entre os vieses (Wake - N1) deve mudar exatamente em ln(200 / 50).
        double diffUniform = uniform.Biases[0] - uniform.Biases[1];
        double diffEmpirical = empirical.Biases[0] - empirical.Biases[1];
        Assert.Equal(Math.Log(200.0 / 50.0), diffEmpirical - diffUniform, precision: 9);
    }

    [Fact]
    public void Train_WithAMissingStage_Throws()
    {
        List<LabeledFeatures> samples = MakeClusters(20).Where(s => s.Stage != SleepStage.N3).ToList();

        Assert.Throws<InvalidOperationException>(() => LdaTrainer.Train(samples));
    }

    [Fact]
    public void Classifier_RejectsModelWithDifferentFeatures()
    {
        LdaModel model = LdaTrainer.Train(MakeClusters(20)) with { FeatureNames = ["outra", "coisa", "a", "b", "c"] };

        Assert.Throws<ArgumentException>(() => new LdaClassifier(model));
    }

    [Fact]
    public void Classify_EndToEnd_FromBandPowers()
    {
        // Treina com características extraídas de potências de banda "de verdade":
        // cada estágio é dominado por uma banda diferente.
        var random = new Random(3);
        var samples = new List<LabeledFeatures>();
        foreach (SleepStage stage in SleepStageExtensions.All)
        {
            for (int i = 0; i < 100; i++)
            {
                double[] relative = new double[5];
                for (int b = 0; b < 5; b++)
                {
                    relative[b] = (b == (int)stage ? 0.7 : 0.075) * (1 + 0.1 * (random.NextDouble() - 0.5));
                }
                double total = relative.Sum();
                var powers = new BandPowers(relative[0] / total, relative[1] / total, relative[2] / total,
                    relative[3] / total, relative[4] / total, TotalPower: 100);
                samples.Add(new LabeledFeatures(FeatureExtractor.Extract(powers), stage));
            }
        }
        var classifier = new LdaClassifier(LdaTrainer.Train(samples));

        // Um sinal dominado por Theta (6 Hz) deve ser classificado como o estágio ligado à banda 1 (N1).
        var spectral = new SpectralAnalyzer();
        StagePrediction prediction = classifier.Classify(spectral.Analyze(TestSignals.Sine(6.0)));

        Assert.Equal(SleepStage.N1, prediction.Stage);
    }
}
