namespace NeuroGuard.Core.Signal;

/// <summary>
/// Resultado da análise espectral de uma época: quanto da energia do sinal está em cada banda.
/// </summary>
/// <param name="Delta">Potência relativa da banda Delta (0 a 1).</param>
/// <param name="Theta">Potência relativa da banda Theta (0 a 1).</param>
/// <param name="Alpha">Potência relativa da banda Alfa (0 a 1).</param>
/// <param name="Sigma">Potência relativa da banda Sigma (0 a 1).</param>
/// <param name="Beta">Potência relativa da banda Beta (0 a 1).</param>
/// <param name="TotalPower">
/// Potência absoluta total na faixa analisada (0,5–30 Hz), em µV². Indica a "força" do sinal.
/// </param>
/// <remarks>
/// A potência relativa de uma banda é a sua energia dividida pela energia total da faixa
/// analisada. Os cinco valores relativos somam 1 (ou 0, se o sinal for totalmente plano).
/// Usar valores relativos torna a análise independente da amplitude do sinal, o que ajuda a
/// comparar pessoas e equipamentos diferentes.
/// </remarks>
public readonly record struct BandPowers(
    double Delta,
    double Theta,
    double Alpha,
    double Sigma,
    double Beta,
    double TotalPower)
{
    /// <summary>Potências relativas na ordem de <see cref="EegBands.All"/>: Delta, Theta, Alpha, Sigma, Beta.</summary>
    public double[] ToRelativeArray() => [Delta, Theta, Alpha, Sigma, Beta];
}
