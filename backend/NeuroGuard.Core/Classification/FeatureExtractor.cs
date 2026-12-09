using NeuroGuard.Core.Signal;

namespace NeuroGuard.Core.Classification;

/// <summary>
/// Transforma as potências das bandas nos números ("características") que o classificador usa.
/// </summary>
/// <remarks>
/// Usamos o logaritmo (base 10) da potência relativa de cada banda. O logaritmo é útil porque as
/// potências variam em ordens de grandeza (ex.: Delta pode ser 0,9 e Sigma 0,01), e o logaritmo
/// aproxima essa distribuição de uma curva normal, que é o que o LDA assume.
/// </remarks>
public static class FeatureExtractor
{
    /// <summary>Quantidade de características: uma por banda.</summary>
    public static int FeatureCount => EegBands.All.Count;

    /// <summary>Nomes das características, na mesma ordem do vetor devolvido por <see cref="Extract"/>.</summary>
    public static IReadOnlyList<string> FeatureNames { get; } =
        EegBands.All.Select(band => $"log10({band.Name})").ToArray();

    /// <summary>Piso aplicado antes do log, para nunca calcular log10(0) (que seria -infinito).</summary>
    private const double MinimumRelativePower = 1e-6;

    /// <summary>Calcula o vetor de características de uma época.</summary>
    public static double[] Extract(BandPowers powers)
    {
        double[] relative = powers.ToRelativeArray();
        var features = new double[relative.Length];
        for (int i = 0; i < relative.Length; i++)
        {
            features[i] = Math.Log10(Math.Max(relative[i], MinimumRelativePower));
        }
        return features;
    }
}
