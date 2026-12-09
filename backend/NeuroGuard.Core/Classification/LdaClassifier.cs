using NeuroGuard.Core.Domain;
using NeuroGuard.Core.Signal;

namespace NeuroGuard.Core.Classification;

/// <summary>
/// Classificador de estágios do sono baseado em um <see cref="LdaModel"/> treinado.
/// </summary>
public sealed class LdaClassifier : IStageClassifier
{
    private readonly SleepStage[] _classes;
    private readonly double[][] _weights;
    private readonly double[] _biases;

    /// <exception cref="ArgumentException">Se o modelo for incompatível com as características atuais.</exception>
    public LdaClassifier(LdaModel model)
    {
        ArgumentNullException.ThrowIfNull(model);

        if (!model.FeatureNames.SequenceEqual(FeatureExtractor.FeatureNames))
        {
            throw new ArgumentException(
                "O modelo foi treinado com características diferentes das atuais. Treine-o novamente.",
                nameof(model));
        }
        if (model.Classes.Count != model.Weights.Length || model.Classes.Count != model.Biases.Length)
        {
            throw new ArgumentException("Modelo inconsistente: pesos, vieses e classes têm tamanhos diferentes.", nameof(model));
        }
        if (model.Weights.Any(row => row.Length != FeatureExtractor.FeatureCount))
        {
            throw new ArgumentException("Modelo inconsistente: número de pesos por classe incorreto.", nameof(model));
        }

        _classes = model.Classes.Select(SleepStageExtensions.ParseCode).ToArray();
        _weights = model.Weights;
        _biases = model.Biases;
    }

    /// <inheritdoc />
    public StagePrediction Classify(BandPowers powers) =>
        ClassifyFeatures(FeatureExtractor.Extract(powers));

    /// <summary>Classifica um vetor de características já calculado.</summary>
    public StagePrediction ClassifyFeatures(IReadOnlyList<double> features)
    {
        // Pontuação linear de cada estágio.
        var scores = new double[_classes.Length];
        for (int c = 0; c < _classes.Length; c++)
        {
            double score = _biases[c];
            for (int f = 0; f < features.Count; f++)
            {
                score += _weights[c][f] * features[f];
            }
            scores[c] = score;
        }

        // Softmax: transforma as pontuações em probabilidades que somam 1.
        // Subtrair o maior valor antes do exp() evita estouro numérico.
        double max = scores.Max();
        double[] exp = scores.Select(s => Math.Exp(s - max)).ToArray();
        double sum = exp.Sum();

        var probabilities = new Dictionary<SleepStage, double>();
        int best = 0;
        for (int c = 0; c < _classes.Length; c++)
        {
            probabilities[_classes[c]] = exp[c] / sum;
            if (scores[c] > scores[best])
            {
                best = c;
            }
        }
        return new StagePrediction(_classes[best], probabilities);
    }
}
