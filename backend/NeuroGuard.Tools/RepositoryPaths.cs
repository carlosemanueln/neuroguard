using NeuroGuard.Core.Classification;
using NeuroGuard.Core.Data;
using NeuroGuard.Core.Signal;

namespace NeuroGuard.Tools;

/// <summary>
/// Localiza as pastas importantes do repositório, a partir de onde o programa está rodando.
/// </summary>
internal static class RepositoryPaths
{
    /// <summary>Raiz do repositório (a pasta que contém backend/NeuroGuard.sln).</summary>
    public static string Root { get; } = FindRoot();

    public static string ProcessedData => Path.Combine(Root, "data", "processed");

    public static string DefaultModel => Path.Combine(Root, "backend", "NeuroGuard.Api", "Models", "lda-model.json");

    public static string ResultsDirectory => Path.Combine(Root, "docs", "results");

    private static string FindRoot()
    {
        var directory = new DirectoryInfo(AppContext.BaseDirectory);
        while (directory is not null)
        {
            if (File.Exists(Path.Combine(directory.FullName, "backend", "NeuroGuard.sln")))
            {
                return directory.FullName;
            }
            directory = directory.Parent;
        }
        throw new InvalidOperationException(
            "Não encontrei a raiz do repositório. Execute o programa de dentro da pasta do projeto.");
    }
}

/// <summary>
/// Transforma gravações em tabelas de características (uma linha por época).
/// </summary>
internal static class FeatureTable
{
    /// <summary>Lê a gravação, analisa cada época com a FFT e extrai as características.</summary>
    public static IReadOnlyList<LabeledFeatures> Compute(ProcessedRecording recording, SpectralAnalyzer analyzer)
    {
        var rows = new List<LabeledFeatures>(recording.EpochCount);
        foreach (LabeledEpoch epoch in recording.ReadLabeledEpochs())
        {
            BandPowers powers = analyzer.Analyze(epoch.Samples);
            rows.Add(new LabeledFeatures(FeatureExtractor.Extract(powers), epoch.TrueStage));
        }
        return rows;
    }

    /// <summary>Calcula as características de várias gravações, mostrando o progresso no console.</summary>
    public static Dictionary<string, IReadOnlyList<LabeledFeatures>> ComputeAll(
        IReadOnlyList<ProcessedRecording> recordings)
    {
        var analyzer = new SpectralAnalyzer();
        var result = new Dictionary<string, IReadOnlyList<LabeledFeatures>>();
        foreach (ProcessedRecording recording in recordings)
        {
            result[recording.Id] = Compute(recording, analyzer);
            Console.WriteLine($"  {recording.Id}: {result[recording.Id].Count} épocas analisadas");
        }
        return result;
    }
}
