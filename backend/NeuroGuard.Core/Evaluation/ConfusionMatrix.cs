using NeuroGuard.Core.Domain;

namespace NeuroGuard.Core.Evaluation;

/// <summary>
/// Matriz de confusão: conta, para cada par (estágio verdadeiro, estágio previsto), quantas épocas ocorreram.
/// As linhas são o estágio verdadeiro e as colunas, o previsto. A diagonal são os acertos.
/// </summary>
public sealed class ConfusionMatrix
{
    private static readonly int Size = SleepStageExtensions.All.Count;

    // [verdadeiro, previsto]
    private readonly long[,] _counts = new long[Size, Size];

    /// <summary>Registra uma época.</summary>
    public void Add(SleepStage actual, SleepStage predicted, long count = 1) =>
        _counts[(int)actual, (int)predicted] += count;

    /// <summary>Soma outra matriz a esta (útil para juntar várias gravações).</summary>
    public void Add(ConfusionMatrix other)
    {
        for (int i = 0; i < Size; i++)
        {
            for (int j = 0; j < Size; j++)
            {
                _counts[i, j] += other._counts[i, j];
            }
        }
    }

    /// <summary>Quantas épocas de <paramref name="actual"/> foram previstas como <paramref name="predicted"/>.</summary>
    public long Count(SleepStage actual, SleepStage predicted) => _counts[(int)actual, (int)predicted];

    /// <summary>Total de épocas.</summary>
    public long Total
    {
        get
        {
            long total = 0;
            foreach (long value in _counts)
            {
                total += value;
            }
            return total;
        }
    }

    /// <summary>Quantas épocas realmente pertencem ao estágio (soma da linha).</summary>
    public long Support(SleepStage stage)
    {
        long sum = 0;
        for (int j = 0; j < Size; j++)
        {
            sum += _counts[(int)stage, j];
        }
        return sum;
    }

    /// <summary>Quantas épocas foram previstas como o estágio (soma da coluna).</summary>
    public long PredictedCount(SleepStage stage)
    {
        long sum = 0;
        for (int i = 0; i < Size; i++)
        {
            sum += _counts[i, (int)stage];
        }
        return sum;
    }

    /// <summary>Fração de acertos (de 0 a 1). Enganosa quando os estágios são muito desbalanceados.</summary>
    public double Accuracy
    {
        get
        {
            long total = Total;
            if (total == 0)
            {
                return 0;
            }
            long correct = 0;
            for (int i = 0; i < Size; i++)
            {
                correct += _counts[i, i];
            }
            return (double)correct / total;
        }
    }

    /// <summary>
    /// Revocação (sensibilidade): das épocas que realmente são do estágio, quantas foram encontradas.
    /// Vale 0 se o estágio não aparece nos dados (confira <see cref="Support"/>).
    /// </summary>
    public double Recall(SleepStage stage)
    {
        long support = Support(stage);
        return support == 0 ? 0 : (double)_counts[(int)stage, (int)stage] / support;
    }

    /// <summary>
    /// Precisão: das épocas que o sistema chamou de estágio X, quantas realmente eram X.
    /// Vale 0 se o estágio nunca foi previsto.
    /// </summary>
    public double Precision(SleepStage stage)
    {
        long predicted = PredictedCount(stage);
        return predicted == 0 ? 0 : (double)_counts[(int)stage, (int)stage] / predicted;
    }

    /// <summary>F1: média harmônica entre precisão e revocação.</summary>
    public double F1(SleepStage stage)
    {
        double precision = Precision(stage);
        double recall = Recall(stage);
        return precision + recall == 0 ? 0 : 2 * precision * recall / (precision + recall);
    }

    /// <summary>
    /// F1 médio dos estágios, dando o mesmo peso a cada um. Considera só os estágios que aparecem nos dados.
    /// Mostra melhor a qualidade geral que a acurácia quando há estágios raros (como o N1).
    /// </summary>
    public double MacroF1
    {
        get
        {
            var present = SleepStageExtensions.All.Where(stage => Support(stage) > 0).ToList();
            return present.Count == 0 ? 0 : present.Average(F1);
        }
    }

    /// <summary>
    /// Kappa de Cohen: concordância entre o sistema e o especialista, descontando a que ocorreria por acaso.
    /// 1 = concordância perfeita; 0 = igual ao acaso; abaixo de 0 = pior que o acaso.
    /// É a medida padrão na literatura de classificação do sono.
    /// </summary>
    public double CohenKappa
    {
        get
        {
            long total = Total;
            if (total == 0)
            {
                return 0;
            }

            double observed = Accuracy;

            // Concordância esperada ao acaso: para cada estágio, a chance de o especialista e o
            // sistema o escolherem juntos se fossem independentes.
            double expected = 0;
            foreach (SleepStage stage in SleepStageExtensions.All)
            {
                expected += (double)Support(stage) * PredictedCount(stage) / ((double)total * total);
            }

            return Math.Abs(1 - expected) < 1e-12 ? 0 : (observed - expected) / (1 - expected);
        }
    }

    /// <summary>Contagens como matriz de linhas (verdadeiro) por colunas (previsto), na ordem de <see cref="SleepStageExtensions.All"/>.</summary>
    public long[][] ToArray()
    {
        var rows = new long[Size][];
        for (int i = 0; i < Size; i++)
        {
            rows[i] = new long[Size];
            for (int j = 0; j < Size; j++)
            {
                rows[i][j] = _counts[i, j];
            }
        }
        return rows;
    }
}
