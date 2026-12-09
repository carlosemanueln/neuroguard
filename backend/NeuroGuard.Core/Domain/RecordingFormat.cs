namespace NeuroGuard.Core.Domain;

/// <summary>
/// Constantes do formato dos dados preparados por <c>data/prepare_dataset.py</c>.
/// Se o script de preparação mudar, estes valores devem mudar junto.
/// </summary>
public static class RecordingFormat
{
    /// <summary>Taxa de amostragem do sinal, em Hz (amostras por segundo).</summary>
    public const int SamplingRateHz = 100;

    /// <summary>Duração de uma época (bloco rotulado pelos especialistas), em segundos.</summary>
    public const int EpochSeconds = 30;

    /// <summary>Número de amostras em uma época: 30 s x 100 Hz = 3000.</summary>
    public const int SamplesPerEpoch = EpochSeconds * SamplingRateHz;
}
