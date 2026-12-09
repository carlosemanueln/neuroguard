using System.Text;
using NeuroGuard.Core.Classification;
using NeuroGuard.Core.Data;
using NeuroGuard.Core.Evaluation;

namespace NeuroGuard.Tools.Commands;

/// <summary>
/// Validação cruzada "deixe uma gravação de fora" (leave-one-recording-out).
/// </summary>
/// <remarks>
/// Para cada gravação do conjunto de desenvolvimento: treina com todas as OUTRAS e testa nela.
/// Como a gravação testada nunca participa do treino, o resultado estima como o modelo se sai
/// com uma pessoa nova. Serve para escolher configurações (ex.: probabilidades a priori)
/// SEM usar os conjuntos de teste, que ficam reservados para a avaliação final.
/// </remarks>
internal static class CrossValidateCommand
{
    private sealed record Configuration(string Name, bool UniformPriors);

    private static readonly Configuration[] Configurations =
    [
        new("Probabilidades a priori uniformes", UniformPriors: true),
        new("Probabilidades a priori empíricas (frequência dos estágios)", UniformPriors: false),
    ];

    public static int Run(CommandLineOptions options)
    {
        string dataset = options.Get("dataset", "sleep-edf-dev");
        if (!dataset.EndsWith("-dev", StringComparison.Ordinal))
        {
            throw new ArgumentException(
                "A validação cruzada é para escolher configurações e só pode usar o conjunto de desenvolvimento (nome terminado em '-dev').");
        }

        var catalog = new ProcessedDataCatalog(options.Get("data", RepositoryPaths.ProcessedData));
        IReadOnlyList<ProcessedRecording> recordings = catalog.InDataset(dataset);
        if (recordings.Count < 2)
        {
            throw new InvalidOperationException($"O conjunto '{dataset}' precisa de ao menos 2 gravações.");
        }

        Console.WriteLine($"Calculando características de {recordings.Count} gravações de '{dataset}'...");
        Dictionary<string, IReadOnlyList<LabeledFeatures>> features = FeatureTable.ComputeAll(recordings);
        Console.WriteLine();

        var markdown = new StringBuilder();
        markdown.AppendLine($"# Validação cruzada — {dataset}");
        markdown.AppendLine();
        markdown.AppendLine("Cada gravação é testada com um modelo treinado nas demais (deixe uma de fora).");
        markdown.AppendLine("Usada apenas para escolher configurações; os conjuntos de teste não participam.");
        markdown.AppendLine();

        var summary = new List<(Configuration Config, ClassificationReport Report)>();
        foreach (Configuration config in Configurations)
        {
            var perRecording = new List<RecordingResult>();
            var pooled = new ConfusionMatrix();

            foreach (ProcessedRecording heldOut in recordings)
            {
                List<LabeledFeatures> training = recordings
                    .Where(r => r.Id != heldOut.Id)
                    .SelectMany(r => features[r.Id])
                    .ToList();

                var classifier = new LdaClassifier(LdaTrainer.Train(training, uniformPriors: config.UniformPriors));
                ConfusionMatrix matrix = ClassifierEvaluator.Evaluate(classifier, features[heldOut.Id]);

                perRecording.Add(new RecordingResult(heldOut.Id, ClassificationReport.From(matrix)));
                pooled.Add(matrix);
            }

            ClassificationReport pooledReport = ClassificationReport.From(pooled);
            summary.Add((config, pooledReport));

            Console.WriteLine(ReportFormatter.ToText(config.Name, perRecording, pooledReport));

            markdown.AppendLine($"## {config.Name}");
            markdown.AppendLine();
            markdown.Append(ReportFormatter.MarkdownBody(perRecording, pooledReport, headingLevel: 3));
            markdown.AppendLine();
        }

        Console.WriteLine("Comparação das configurações (todas as gravações juntas)");
        foreach (var (config, report) in summary)
        {
            Console.WriteLine($"  {config.Name}: acurácia {report.Accuracy * 100:F1}%, kappa {report.Kappa:F3}, F1 macro {report.MacroF1:F3}");
        }

        string reportPath = options.Get("report", Path.Combine(RepositoryPaths.ResultsDirectory, $"crossval-{dataset}.md"));
        ReportFormatter.WriteFile(reportPath, markdown.ToString());
        Console.WriteLine($"\nRelatório salvo em: {reportPath}");
        return 0;
    }
}
