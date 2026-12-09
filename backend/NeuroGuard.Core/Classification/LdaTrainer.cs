using MathNet.Numerics.LinearAlgebra;
using NeuroGuard.Core.Domain;

namespace NeuroGuard.Core.Classification;

/// <summary>
/// Uma época já transformada em características, junto com o estágio correto (rótulo do especialista).
/// </summary>
/// <param name="Features">Vetor de características (veja <see cref="FeatureExtractor"/>).</param>
/// <param name="Stage">Estágio verdadeiro.</param>
public sealed record LabeledFeatures(double[] Features, SleepStage Stage);

/// <summary>
/// Treina um <see cref="LdaModel"/> a partir de épocas rotuladas.
/// </summary>
/// <remarks>
/// <para>
/// A ideia do LDA: supõe-se que as características de cada estágio formam uma nuvem em formato
/// de elipse, e que todas as nuvens têm a mesma forma, mudando apenas o centro. Assim, basta
/// estimar o centro (média) de cada estágio e a forma comum (covariância agrupada).
/// </para>
/// <para>
/// A fronteira entre dois estágios é então uma reta (ou um plano) equidistante dos dois centros,
/// "medindo distância" de forma que respeite a forma das nuvens.
/// </para>
/// </remarks>
public static class LdaTrainer
{
    /// <param name="samples">Épocas rotuladas. Todos os cinco estágios devem aparecer pelo menos 2 vezes.</param>
    /// <param name="description">Texto registrado no modelo para rastreabilidade (ex.: qual base foi usada).</param>
    /// <param name="regularization">
    /// Pequena constante somada à diagonal da covariância (proporcional ao seu tamanho médio).
    /// Como as potências relativas somam 1, as características são muito correlacionadas, e esta
    /// "folga" mantém a matriz invertível e o resultado estável.
    /// </param>
    /// <param name="uniformPriors">
    /// Se verdadeiro, todos os estágios têm a mesma probabilidade a priori. Se falso, usa-se a
    /// frequência de cada estágio nos dados, o que favorece o estágio mais comum (N2).
    /// </param>
    public static LdaModel Train(
        IReadOnlyList<LabeledFeatures> samples,
        string description = "",
        double regularization = 1e-3,
        bool uniformPriors = true)
    {
        ArgumentNullException.ThrowIfNull(samples);
        int featureCount = FeatureExtractor.FeatureCount;
        if (samples.Any(s => s.Features.Length != featureCount))
        {
            throw new ArgumentException($"Todas as amostras devem ter {featureCount} características.", nameof(samples));
        }

        IReadOnlyList<SleepStage> stages = SleepStageExtensions.All;
        var byStage = stages.ToDictionary(stage => stage, stage => samples.Where(s => s.Stage == stage).ToList());
        foreach (var (stage, group) in byStage)
        {
            if (group.Count < 2)
            {
                throw new InvalidOperationException(
                    $"O estágio {stage.ToCode()} tem {group.Count} amostra(s); são necessárias ao menos 2.");
            }
        }

        // 1) Centro (média) de cada estágio.
        var means = new Dictionary<SleepStage, Vector<double>>();
        foreach (var (stage, group) in byStage)
        {
            Vector<double> sum = Vector<double>.Build.Dense(featureCount);
            foreach (var sample in group)
            {
                sum += Vector<double>.Build.DenseOfArray(sample.Features);
            }
            means[stage] = sum / group.Count;
        }

        // 2) Forma comum das nuvens (covariância agrupada): média dos desvios em relação ao centro
        //    do próprio estágio, somando todos os estágios.
        Matrix<double> scatter = Matrix<double>.Build.Dense(featureCount, featureCount);
        foreach (var (stage, group) in byStage)
        {
            foreach (var sample in group)
            {
                Vector<double> deviation = Vector<double>.Build.DenseOfArray(sample.Features) - means[stage];
                scatter += deviation.OuterProduct(deviation);
            }
        }
        // Graus de liberdade: total de amostras menos o número de médias estimadas.
        Matrix<double> covariance = scatter / (samples.Count - stages.Count);

        // Regularização (veja o parâmetro): soma uma fração do tamanho médio na diagonal.
        double ridge = regularization * covariance.Trace() / featureCount;
        covariance += Matrix<double>.Build.DiagonalIdentity(featureCount) * ridge;

        // 3) Pesos e vieses. Resolver (covariância · w = média) é equivalente a w = covariância⁻¹ · média,
        //    porém mais estável do que inverter a matriz.
        var factorization = covariance.Cholesky();
        var weights = new double[stages.Count][];
        var biases = new double[stages.Count];
        for (int c = 0; c < stages.Count; c++)
        {
            SleepStage stage = stages[c];
            Vector<double> w = factorization.Solve(means[stage]);
            double prior = uniformPriors ? 1.0 / stages.Count : (double)byStage[stage].Count / samples.Count;

            weights[c] = w.ToArray();
            biases[c] = -0.5 * means[stage].DotProduct(w) + Math.Log(prior);
        }

        return new LdaModel(
            Version: LdaModel.CurrentVersion,
            Description: description,
            TrainingSamples: samples.Count,
            FeatureNames: FeatureExtractor.FeatureNames,
            Classes: stages.Select(s => s.ToCode()).ToArray(),
            Weights: weights,
            Biases: biases);
    }
}
