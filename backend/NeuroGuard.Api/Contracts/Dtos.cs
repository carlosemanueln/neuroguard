using NeuroGuard.Api.Data;
using NeuroGuard.Api.Services;
using NeuroGuard.Core.Domain;

namespace NeuroGuard.Api.Contracts;

// Objetos que a API envia e recebe em JSON. Ficam separados das entidades do banco para que
// mudanças no banco não quebrem o front-end, e para expor apenas o que o painel precisa.

/// <summary>Gravação disponível para monitoramento.</summary>
public sealed record RecordingDto(string Code, string Dataset, string Channel, int SourceSamplingRateHz, int EpochCount)
{
    public static RecordingDto From(Recording recording) =>
        new(recording.Code, recording.Dataset, recording.Channel, recording.SourceSamplingRateHz, recording.EpochCount);
}

/// <summary>Pedido para iniciar uma sessão.</summary>
/// <param name="RecordingCode">Gravação a reproduzir (ex.: "SC4041").</param>
/// <param name="SpeedFactor">Velocidade: 1 = tempo real; 30 = uma época por segundo.</param>
public sealed record StartSessionRequest(string? RecordingCode, double SpeedFactor);

/// <summary>Resumo de uma sessão.</summary>
public sealed record SessionDto(
    int Id,
    string RecordingCode,
    string Dataset,
    string Status,
    double SpeedFactor,
    int TotalEpochs,
    int ProcessedEpochs,
    DateTime StartedAtUtc,
    DateTime? FinishedAtUtc,
    string ModelDescription,
    string? Error)
{
    public static SessionDto From(MonitoringSession session) => new(
        session.Id,
        session.RecordingCode,
        session.Recording?.Dataset ?? "",
        session.Status.ToString(),
        session.SpeedFactor,
        session.TotalEpochs,
        session.ProcessedEpochs,
        session.StartedAtUtc,
        session.FinishedAtUtc,
        session.ModelDescription,
        session.Error);
}

/// <summary>Potência relativa (0 a 1) em cada banda de frequência.</summary>
public sealed record BandPowersDto(double Delta, double Theta, double Alpha, double Sigma, double Beta);

/// <summary>Resultado do processamento de uma época.</summary>
public sealed record EpochResultDto(
    int EpochIndex,
    string TrueStage,
    string PredictedStage,
    double Confidence,
    BandPowersDto Bands,
    double TotalPower,
    IReadOnlyDictionary<string, double> Probabilities)
{
    public static EpochResultDto From(EpochResult epoch) => new(
        epoch.EpochIndex,
        epoch.TrueStage.ToCode(),
        epoch.PredictedStage.ToCode(),
        epoch.Confidence,
        new BandPowersDto(epoch.DeltaPower, epoch.ThetaPower, epoch.AlphaPower, epoch.SigmaPower, epoch.BetaPower),
        epoch.TotalPower,
        new Dictionary<string, double>
        {
            [SleepStage.Wake.ToCode()] = epoch.ProbabilityWake,
            [SleepStage.N1.ToCode()] = epoch.ProbabilityN1,
            [SleepStage.N2.ToCode()] = epoch.ProbabilityN2,
            [SleepStage.N3.ToCode()] = epoch.ProbabilityN3,
            [SleepStage.Rem.ToCode()] = epoch.ProbabilityRem,
        });
}

/// <summary>Trecho de sinal para o gráfico ao vivo.</summary>
public sealed record LiveSignalDto(int EpochIndex, int SamplingRateHz, double[] Samples)
{
    public static LiveSignalDto From(LiveSnapshot snapshot) =>
        new(snapshot.EpochIndex, snapshot.SamplingRateHz, snapshot.Samples);
}
