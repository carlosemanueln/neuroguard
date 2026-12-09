using NeuroGuard.Core.Classification;

namespace NeuroGuard.Core.Evaluation;

/// <summary>
/// Mede o quanto um classificador acerta, comparando suas respostas com os rótulos dos especialistas.
/// </summary>
public static class ClassifierEvaluator
{
    /// <summary>
    /// Classifica cada época e monta a matriz de confusão.
    /// </summary>
    /// <param name="classifier">O classificador a avaliar.</param>
    /// <param name="samples">Épocas com o estágio verdadeiro.</param>
    public static ConfusionMatrix Evaluate(LdaClassifier classifier, IEnumerable<LabeledFeatures> samples)
    {
        ArgumentNullException.ThrowIfNull(classifier);
        ArgumentNullException.ThrowIfNull(samples);

        var matrix = new ConfusionMatrix();
        foreach (LabeledFeatures sample in samples)
        {
            matrix.Add(sample.Stage, classifier.ClassifyFeatures(sample.Features).Stage);
        }
        return matrix;
    }
}
