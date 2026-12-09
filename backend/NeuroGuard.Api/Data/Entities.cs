using NeuroGuard.Core.Domain;

namespace NeuroGuard.Api.Data;

/// <summary>
/// Catálogo de gravações disponíveis. É uma cópia, no banco, do <c>manifest.csv</c> gerado por
/// <c>data/prepare_dataset.py</c>, para que as sessões possam se relacionar com uma gravação.
/// </summary>
public class Recording
{
    /// <summary>Identificador da gravação (ex.: "SC4001"). É a chave primária.</summary>
    public string Code { get; set; } = "";

    /// <summary>Conjunto de dados (ex.: "sleep-edf-test").</summary>
    public string Dataset { get; set; } = "";

    /// <summary>Canal de EEG usado.</summary>
    public string Channel { get; set; } = "";

    /// <summary>Taxa de amostragem original, em Hz (antes da reamostragem para 100 Hz).</summary>
    public int SourceSamplingRateHz { get; set; }

    /// <summary>Quantidade de épocas de 30 s.</summary>
    public int EpochCount { get; set; }

    /// <summary>Sessões de monitoramento feitas com esta gravação.</summary>
    public List<MonitoringSession> Sessions { get; set; } = [];
}

/// <summary>Situação de uma sessão de monitoramento.</summary>
public enum SessionStatus
{
    /// <summary>Em andamento.</summary>
    Running,

    /// <summary>Terminou de processar todas as épocas.</summary>
    Completed,

    /// <summary>Interrompida pelo usuário.</summary>
    Stopped,

    /// <summary>A aplicação foi encerrada enquanto a sessão rodava.</summary>
    Interrupted,

    /// <summary>Terminou por causa de um erro.</summary>
    Failed,
}

/// <summary>
/// Uma execução do sistema sobre uma gravação: o "replay" do sinal como se fosse ao vivo.
/// </summary>
public class MonitoringSession
{
    public int Id { get; set; }

    /// <summary>Gravação usada nesta sessão.</summary>
    public string RecordingCode { get; set; } = "";

    public Recording? Recording { get; set; }

    /// <summary>
    /// Velocidade do replay. 1 = tempo real (uma época a cada 30 s); 30 = uma época por segundo.
    /// </summary>
    public double SpeedFactor { get; set; }

    public SessionStatus Status { get; set; }

    /// <summary>Total de épocas da gravação.</summary>
    public int TotalEpochs { get; set; }

    /// <summary>Quantas épocas já foram processadas.</summary>
    public int ProcessedEpochs { get; set; }

    public DateTime StartedAtUtc { get; set; }

    public DateTime? FinishedAtUtc { get; set; }

    /// <summary>Descrição do modelo usado (rastreabilidade: qual modelo gerou estes resultados).</summary>
    public string ModelDescription { get; set; } = "";

    /// <summary>Mensagem de erro, se a sessão falhou.</summary>
    public string? Error { get; set; }

    public List<EpochResult> Epochs { get; set; } = [];
}

/// <summary>
/// Resultado do processamento de uma época de 30 s: análise espectral e estágio previsto.
/// </summary>
public class EpochResult
{
    public long Id { get; set; }

    public int SessionId { get; set; }

    public MonitoringSession? Session { get; set; }

    /// <summary>Número da época dentro da gravação (começa em 0).</summary>
    public int EpochIndex { get; set; }

    /// <summary>Estágio segundo o especialista.</summary>
    public SleepStage TrueStage { get; set; }

    /// <summary>Estágio previsto pelo sistema.</summary>
    public SleepStage PredictedStage { get; set; }

    /// <summary>Probabilidade do estágio previsto (0 a 1).</summary>
    public double Confidence { get; set; }

    // Potências relativas por banda (0 a 1; somam 1).
    public double DeltaPower { get; set; }
    public double ThetaPower { get; set; }
    public double AlphaPower { get; set; }
    public double SigmaPower { get; set; }
    public double BetaPower { get; set; }

    /// <summary>Potência total na faixa de 0,5 a 30 Hz, em µV².</summary>
    public double TotalPower { get; set; }

    // Probabilidade estimada de cada estágio.
    public double ProbabilityWake { get; set; }
    public double ProbabilityN1 { get; set; }
    public double ProbabilityN2 { get; set; }
    public double ProbabilityN3 { get; set; }
    public double ProbabilityRem { get; set; }

    public DateTime ProcessedAtUtc { get; set; }
}
