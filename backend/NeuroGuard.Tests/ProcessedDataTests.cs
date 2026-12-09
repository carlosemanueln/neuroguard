using System.Globalization;
using NeuroGuard.Core.Data;
using NeuroGuard.Core.Domain;

namespace NeuroGuard.Tests;

/// <summary>
/// Cria, numa pasta temporária, uma pequena base de dados no mesmo formato de data/processed.
/// A pasta é apagada ao final do teste.
/// </summary>
internal sealed class FakeProcessedData : IDisposable
{
    public string Root { get; } = Path.Combine(Path.GetTempPath(), "neuroguard-tests-" + Guid.NewGuid().ToString("N"));

    public FakeProcessedData() => Directory.CreateDirectory(Root);

    /// <summary>Cria uma gravação com as épocas indicadas (cada época é uma senoide de 6 Hz).</summary>
    public void AddRecording(string dataset, string id, params string[] stages)
    {
        string folder = Path.Combine(Root, dataset);
        Directory.CreateDirectory(folder);

        var signal = new List<string> { "eeg_uv" };
        foreach (string _ in stages)
        {
            signal.AddRange(TestSignals.Sine(6.0).Select(v => v.ToString("F2", CultureInfo.InvariantCulture)));
        }
        File.WriteAllLines(Path.Combine(folder, $"{id}.signal.csv"), signal);

        var labels = new List<string> { "epoch,stage,source_stage,original_start_s" };
        for (int i = 0; i < stages.Length; i++)
        {
            labels.Add($"{i},{stages[i]},Sleep stage X,{i * 30}");
        }
        File.WriteAllLines(Path.Combine(folder, $"{id}.labels.csv"), labels);

        string manifest = Path.Combine(Root, "manifest.csv");
        if (!File.Exists(manifest))
        {
            File.WriteAllText(manifest, "dataset,recording,channel,source_fs_hz,epochs,first_sleep_s,W,N1,N2,N3,R\n");
        }
        File.AppendAllText(manifest, $"{dataset},{id},EEG Teste,100,{stages.Length},0,0,0,0,0,0\n");
    }

    public void Dispose()
    {
        // Pode ser chamado mais de uma vez (o xUnit e o host de teste ambos descartam o objeto).
        if (Directory.Exists(Root))
        {
            Directory.Delete(Root, recursive: true);
        }
    }
}

public class ProcessedDataTests
{
    [Fact]
    public void Catalog_ListsRecordingsFromManifest()
    {
        using var data = new FakeProcessedData();
        data.AddRecording("conjunto-a", "R1", "W", "N1");
        data.AddRecording("conjunto-b", "R2", "N2");

        var catalog = new ProcessedDataCatalog(data.Root);

        Assert.Equal(2, catalog.Recordings.Count);
        Assert.Equal(["conjunto-a", "conjunto-b"], catalog.Datasets);
        Assert.Single(catalog.InDataset("conjunto-a"));
        Assert.Equal(2, catalog.Find("R1")!.EpochCount);
        Assert.Null(catalog.Find("NAO-EXISTE"));
    }

    [Fact]
    public void Catalog_WithoutManifest_ExplainsHowToFix()
    {
        using var data = new FakeProcessedData();

        var error = Assert.Throws<FileNotFoundException>(() => new ProcessedDataCatalog(data.Root));

        Assert.Contains("prepare_dataset.py", error.Message);
    }

    [Fact]
    public void ReadLabeledEpochs_ReturnsEachEpochWithItsStage()
    {
        using var data = new FakeProcessedData();
        data.AddRecording("d", "R1", "W", "N3", "R");
        ProcessedRecording recording = new ProcessedDataCatalog(data.Root).Find("R1")!;

        List<LabeledEpoch> epochs = recording.ReadLabeledEpochs().ToList();

        Assert.Equal(3, epochs.Count);
        Assert.Equal([SleepStage.Wake, SleepStage.N3, SleepStage.Rem], epochs.Select(e => e.TrueStage));
        Assert.Equal([0, 1, 2], epochs.Select(e => e.Index));
        Assert.All(epochs, e => Assert.Equal(RecordingFormat.SamplesPerEpoch, e.Samples.Length));
    }

    [Fact]
    public void ReadLabeledEpochs_ReturnsIndependentBuffers()
    {
        // O leitor reaproveita um buffer interno; cada época entregue deve ser uma cópia própria.
        using var data = new FakeProcessedData();
        data.AddRecording("d", "R1", "W", "N1");
        ProcessedRecording recording = new ProcessedDataCatalog(data.Root).Find("R1")!;

        List<LabeledEpoch> epochs = recording.ReadLabeledEpochs().ToList();

        Assert.NotSame(epochs[0].Samples, epochs[1].Samples);
        Assert.Equal(epochs[0].Samples[10], epochs[1].Samples[10], precision: 6);
    }

    [Fact]
    public void ReadLabeledEpochs_SignalCutInTheMiddleOfAnEpoch_Throws()
    {
        using var data = new FakeProcessedData();
        data.AddRecording("d", "R1", "W", "N1");
        ProcessedRecording recording = new ProcessedDataCatalog(data.Root).Find("R1")!;
        // Remove as 100 últimas amostras.
        string[] lines = File.ReadAllLines(recording.SignalPath);
        File.WriteAllLines(recording.SignalPath, lines.Take(lines.Length - 100));

        Assert.Throws<InvalidDataException>(() => recording.ReadLabeledEpochs().ToList());
    }

    [Fact]
    public void ReadStages_WhenLabelCountDiffersFromManifest_Throws()
    {
        using var data = new FakeProcessedData();
        data.AddRecording("d", "R1", "W", "N1");
        ProcessedRecording recording = new ProcessedDataCatalog(data.Root).Find("R1")!;
        File.AppendAllText(recording.LabelsPath, "2,N2,Sleep stage 2,60\n");

        Assert.Throws<InvalidDataException>(() => recording.ReadStages());
    }

    [Fact]
    public void ReadLabeledEpochs_WithWrongHeader_Throws()
    {
        using var data = new FakeProcessedData();
        data.AddRecording("d", "R1", "W");
        ProcessedRecording recording = new ProcessedDataCatalog(data.Root).Find("R1")!;
        string[] lines = File.ReadAllLines(recording.SignalPath);
        lines[0] = "outra_coluna";
        File.WriteAllLines(recording.SignalPath, lines);

        Assert.Throws<InvalidDataException>(() => recording.ReadLabeledEpochs().ToList());
    }
}
