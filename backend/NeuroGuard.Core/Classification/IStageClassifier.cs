using NeuroGuard.Core.Domain;
using NeuroGuard.Core.Signal;

namespace NeuroGuard.Core.Classification;

/// <summary>
/// Resultado da classificação de uma época.
/// </summary>
/// <param name="Stage">Estágio mais provável.</param>
/// <param name="Probabilities">Probabilidade estimada de cada estágio; soma 1.</param>
public sealed record StagePrediction(SleepStage Stage, IReadOnlyDictionary<SleepStage, double> Probabilities)
{
    /// <summary>Probabilidade do estágio escolhido (de 0 a 1).</summary>
    public double Confidence => Probabilities[Stage];
}

/// <summary>
/// Contrato de qualquer classificador de estágios. Permite trocar o algoritmo (hoje LDA)
/// sem alterar o restante do sistema.
/// </summary>
public interface IStageClassifier
{
    /// <summary>Classifica uma época a partir das potências de suas bandas.</summary>
    StagePrediction Classify(BandPowers powers);
}
