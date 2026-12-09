using NeuroGuard.Core.Classification;
using NeuroGuard.Core.Data;

namespace NeuroGuard.Tools.Commands;

/// <summary>
/// Treina o modelo final com todas as gravações de um conjunto e o salva em JSON.
/// </summary>
internal static class TrainCommand
{
    public static int Run(CommandLineOptions options)
    {
        string dataset = options.Get("dataset", "sleep-edf-dev");
        if (!dataset.EndsWith("-dev", StringComparison.Ordinal))
        {
            // Treinar com dados de teste invalidaria a avaliação final.
            throw new ArgumentException("O modelo só pode ser treinado com o conjunto de desenvolvimento (nome terminado em '-dev').");
        }

        bool uniformPriors = !options.HasFlag("empirical-priors");
        string modelPath = options.Get("model", RepositoryPaths.DefaultModel);

        var catalog = new ProcessedDataCatalog(options.Get("data", RepositoryPaths.ProcessedData));
        IReadOnlyList<ProcessedRecording> recordings = catalog.InDataset(dataset);
        if (recordings.Count == 0)
        {
            throw new InvalidOperationException($"Nenhuma gravação encontrada no conjunto '{dataset}'.");
        }

        Console.WriteLine($"Calculando características de {recordings.Count} gravações de '{dataset}'...");
        var features = FeatureTable.ComputeAll(recordings);
        List<LabeledFeatures> training = features.Values.SelectMany(rows => rows).ToList();

        string description =
            $"LDA treinado em '{dataset}' ({recordings.Count} gravações: {string.Join(", ", recordings.Select(r => r.Id))}), " +
            $"probabilidades a priori {(uniformPriors ? "uniformes" : "empíricas")}.";

        LdaModel model = LdaTrainer.Train(training, description, uniformPriors: uniformPriors);
        model.Save(modelPath);

        Console.WriteLine();
        Console.WriteLine($"Modelo treinado com {model.TrainingSamples} épocas.");
        Console.WriteLine($"Salvo em: {modelPath}");
        return 0;
    }
}
