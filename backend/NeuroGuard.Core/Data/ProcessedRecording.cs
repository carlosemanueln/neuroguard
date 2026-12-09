using System.Globalization;
using NeuroGuard.Core.Domain;

namespace NeuroGuard.Core.Data;

/// <summary>Uma época de EEG junto com o estágio correto.</summary>
/// <param name="Index">Número da época dentro da gravação (começa em 0).</param>
/// <param name="TrueStage">Estágio rotulado pelo especialista.</param>
/// <param name="Samples">As 3000 amostras da época, em microvolts.</param>
public sealed record LabeledEpoch(int Index, SleepStage TrueStage, double[] Samples);

/// <summary>
/// Uma gravação preparada por <c>data/prepare_dataset.py</c>: um arquivo de sinal e um de rótulos.
/// </summary>
/// <remarks>
/// Formato dos arquivos (veja <c>data/README.md</c>):
/// <list type="bullet">
///   <item><c>&lt;id&gt;.signal.csv</c>: cabeçalho <c>eeg_uv</c> e uma amostra por linha. A época k ocupa
///         as linhas de k*3000 a k*3000 + 2999.</item>
///   <item><c>&lt;id&gt;.labels.csv</c>: uma linha por época, na mesma ordem do sinal.</item>
/// </list>
/// </remarks>
/// <param name="Dataset">Nome do conjunto (ex.: "sleep-edf-dev").</param>
/// <param name="Id">Identificador da gravação (ex.: "SC4001").</param>
/// <param name="Channel">Canal de EEG usado.</param>
/// <param name="SourceSamplingRateHz">Taxa de amostragem original (antes de reamostrar para 100 Hz).</param>
/// <param name="EpochCount">Número de épocas.</param>
/// <param name="SignalPath">Caminho do arquivo de sinal.</param>
/// <param name="LabelsPath">Caminho do arquivo de rótulos.</param>
public sealed record ProcessedRecording(
    string Dataset,
    string Id,
    string Channel,
    int SourceSamplingRateHz,
    int EpochCount,
    string SignalPath,
    string LabelsPath)
{
    private const string SignalHeader = "eeg_uv";

    /// <summary>Lê o estágio verdadeiro de cada época, em ordem.</summary>
    public IReadOnlyList<SleepStage> ReadStages()
    {
        string[] lines = File.ReadAllLines(LabelsPath);
        if (lines.Length == 0)
        {
            throw new InvalidDataException($"Arquivo de rótulos vazio: {LabelsPath}");
        }

        string[] header = lines[0].Split(',');
        int stageColumn = Array.IndexOf(header, "stage");
        if (stageColumn < 0)
        {
            throw new InvalidDataException($"Coluna 'stage' ausente em {LabelsPath}");
        }

        var stages = new List<SleepStage>(lines.Length - 1);
        for (int i = 1; i < lines.Length; i++)
        {
            if (string.IsNullOrWhiteSpace(lines[i]))
            {
                continue;
            }
            stages.Add(SleepStageExtensions.ParseCode(lines[i].Split(',')[stageColumn]));
        }

        if (stages.Count != EpochCount)
        {
            throw new InvalidDataException(
                $"{Id}: o manifesto indica {EpochCount} épocas, mas o arquivo de rótulos tem {stages.Count}.");
        }
        return stages;
    }

    /// <summary>
    /// Lê as épocas uma a uma, sem carregar o arquivo inteiro na memória.
    /// A leitura é preguiçosa: o arquivo só é percorrido enquanto o chamador consome o resultado.
    /// </summary>
    public IEnumerable<LabeledEpoch> ReadLabeledEpochs()
    {
        IReadOnlyList<SleepStage> stages = ReadStages();

        using var reader = new StreamReader(SignalPath);
        string? header = reader.ReadLine();
        if (header?.Trim() != SignalHeader)
        {
            throw new InvalidDataException($"Cabeçalho inesperado em {SignalPath}: '{header}'. Esperado '{SignalHeader}'.");
        }

        int epochIndex = 0;
        int position = 0;
        var buffer = new double[RecordingFormat.SamplesPerEpoch];

        string? line;
        while ((line = reader.ReadLine()) is not null)
        {
            buffer[position++] = double.Parse(line, NumberStyles.Float, CultureInfo.InvariantCulture);

            if (position == buffer.Length)
            {
                if (epochIndex >= stages.Count)
                {
                    throw new InvalidDataException($"{Id}: o sinal tem mais épocas do que os rótulos.");
                }
                // Entrega uma cópia, porque o buffer é reaproveitado para a próxima época.
                yield return new LabeledEpoch(epochIndex, stages[epochIndex], (double[])buffer.Clone());
                epochIndex++;
                position = 0;
            }
        }

        if (position != 0)
        {
            throw new InvalidDataException(
                $"{Id}: o sinal termina no meio de uma época ({position} amostras sobrando).");
        }
        if (epochIndex != stages.Count)
        {
            throw new InvalidDataException(
                $"{Id}: o sinal tem {epochIndex} épocas, mas há {stages.Count} rótulos.");
        }
    }
}
