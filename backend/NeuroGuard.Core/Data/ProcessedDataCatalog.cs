namespace NeuroGuard.Core.Data;

/// <summary>
/// Catálogo das gravações disponíveis. Lê o <c>manifest.csv</c> gerado por <c>data/prepare_dataset.py</c>.
/// </summary>
public sealed class ProcessedDataCatalog
{
    private readonly List<ProcessedRecording> _recordings;

    /// <param name="processedDirectory">Pasta <c>data/processed</c>.</param>
    /// <exception cref="FileNotFoundException">Se o manifesto não existir (dados ainda não preparados).</exception>
    public ProcessedDataCatalog(string processedDirectory)
    {
        string manifestPath = Path.Combine(processedDirectory, "manifest.csv");
        if (!File.Exists(manifestPath))
        {
            throw new FileNotFoundException(
                $"Manifesto não encontrado em '{manifestPath}'. Prepare os dados com: python data/prepare_dataset.py",
                manifestPath);
        }

        _recordings = ParseManifest(manifestPath, processedDirectory);
    }

    /// <summary>Todas as gravações, na ordem do manifesto.</summary>
    public IReadOnlyList<ProcessedRecording> Recordings => _recordings;

    /// <summary>Nomes dos conjuntos disponíveis (ex.: "sleep-edf-dev").</summary>
    public IReadOnlyList<string> Datasets => _recordings.Select(r => r.Dataset).Distinct().ToList();

    /// <summary>Gravações de um conjunto.</summary>
    public IReadOnlyList<ProcessedRecording> InDataset(string dataset) =>
        _recordings.Where(r => r.Dataset == dataset).ToList();

    /// <summary>Procura uma gravação pelo identificador (ex.: "SC4001"). Devolve null se não existir.</summary>
    public ProcessedRecording? Find(string id) => _recordings.FirstOrDefault(r => r.Id == id);

    private static List<ProcessedRecording> ParseManifest(string manifestPath, string processedDirectory)
    {
        string[] lines = File.ReadAllLines(manifestPath);
        string[] header = lines[0].Split(',');

        // Procura as colunas pelo nome, para o código não quebrar se a ordem das colunas mudar.
        int Column(string name) => Array.IndexOf(header, name) is var index and >= 0
            ? index
            : throw new InvalidDataException($"Coluna '{name}' ausente em {manifestPath}");

        int dataset = Column("dataset");
        int recording = Column("recording");
        int channel = Column("channel");
        int sourceFs = Column("source_fs_hz");
        int epochs = Column("epochs");

        var result = new List<ProcessedRecording>();
        foreach (string line in lines.Skip(1).Where(l => !string.IsNullOrWhiteSpace(l)))
        {
            string[] cells = line.Split(',');
            string folder = Path.Combine(processedDirectory, cells[dataset]);
            result.Add(new ProcessedRecording(
                Dataset: cells[dataset],
                Id: cells[recording],
                Channel: cells[channel],
                SourceSamplingRateHz: int.Parse(cells[sourceFs]),
                EpochCount: int.Parse(cells[epochs]),
                SignalPath: Path.Combine(folder, $"{cells[recording]}.signal.csv"),
                LabelsPath: Path.Combine(folder, $"{cells[recording]}.labels.csv")));
        }
        return result;
    }
}
