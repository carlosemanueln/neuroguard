using NeuroGuard.Core.Classification;
using NeuroGuard.Core.Data;
using NeuroGuard.Core.Evaluation;

namespace NeuroGuard.Tools.Commands;

/// <summary>
/// Avalia um modelo já treinado em um conjunto de dados e grava o relatório.
/// </summary>
/// <remarks>
/// Os conjuntos de teste (por exemplo, "sleep-edf-test" e "hmc-external") só devem ser avaliados
/// UMA vez, depois que o modelo está definitivamente fixado. Se olharmos o resultado e ajustarmos
/// o modelo para melhorá-lo, o teste deixa de medir o desempenho com dados novos. Por isso estes
/// conjuntos exigem a bandeira <c>--final</c>, que funciona como uma confirmação consciente.
/// </remarks>
internal static class EvaluateCommand
{
    public static int Run(CommandLineOptions options)
    {
        string dataset = options.Get("dataset")
            ?? throw new ArgumentException("Informe o conjunto com --dataset (ex.: sleep-edf-test).");

        bool isDevelopmentSet = dataset.EndsWith("-dev", StringComparison.Ordinal);
        if (!isDevelopmentSet && !options.HasFlag("final"))
        {
            throw new ArgumentException(
                $"'{dataset}' é um conjunto de teste e deve ser avaliado uma única vez, com o modelo já definitivo. " +
                "Se tiver certeza, repita o comando com --final.");
        }

        string modelPath = options.Get("model", RepositoryPaths.DefaultModel);
        LdaModel model = LdaModel.Load(modelPath);
        var classifier = new LdaClassifier(model);

        var catalog = new ProcessedDataCatalog(options.Get("data", RepositoryPaths.ProcessedData));
        IReadOnlyList<ProcessedRecording> recordings = catalog.InDataset(dataset);
        if (recordings.Count == 0)
        {
            throw new InvalidOperationException($"Nenhuma gravação encontrada no conjunto '{dataset}'.");
        }

        Console.WriteLine($"Avaliando '{dataset}' ({recordings.Count} gravações) com o modelo: {model.Description}");
        var features = FeatureTable.ComputeAll(recordings);

        var perRecording = new List<RecordingResult>();
        var pooled = new ConfusionMatrix();
        foreach (ProcessedRecording recording in recordings)
        {
            ConfusionMatrix matrix = ClassifierEvaluator.Evaluate(classifier, features[recording.Id]);
            perRecording.Add(new RecordingResult(recording.Id, ClassificationReport.From(matrix)));
            pooled.Add(matrix);
        }
        ClassificationReport pooledReport = ClassificationReport.From(pooled);

        Console.WriteLine();
        Console.WriteLine(ReportFormatter.ToText($"Avaliação — {dataset}", perRecording, pooledReport));

        string channels = string.Join(", ", recordings.Select(r => r.Channel).Distinct());
        string[] notes =
        [
            $"Conjunto: {dataset} ({recordings.Count} gravações: {string.Join(", ", recordings.Select(r => r.Id))}).",
            $"Canal de EEG: {channels}.",
            $"Modelo: {model.Description} Treinado com {model.TrainingSamples} épocas.",
            isDevelopmentSet
                ? "Conjunto de desenvolvimento: os resultados são otimistas, pois o modelo foi treinado nestas mesmas gravações."
                : "Conjunto de teste: o modelo nunca viu estas gravações. Avaliação única, sem ajustes posteriores.",
            $"Gerado em {DateTime.UtcNow:yyyy-MM-dd HH:mm} UTC.",
        ];

        string reportPath = options.Get("report", Path.Combine(RepositoryPaths.ResultsDirectory, $"evaluation-{dataset}.md"));
        ReportFormatter.WriteFile(reportPath, ReportFormatter.ToMarkdown($"Avaliação — {dataset}", notes, perRecording, pooledReport));
        Console.WriteLine($"Relatório salvo em: {reportPath}");
        return 0;
    }
}
