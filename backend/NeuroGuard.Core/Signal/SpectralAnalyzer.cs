using System.Numerics;
using MathNet.Numerics.IntegralTransforms;
using NeuroGuard.Core.Domain;

namespace NeuroGuard.Core.Signal;

/// <summary>
/// Faz a análise espectral de uma época de EEG: converte o sinal do domínio do tempo para o
/// domínio da frequência (FFT) e mede a energia em cada banda (Delta, Theta, Alpha, Sigma, Beta).
/// </summary>
/// <remarks>
/// Passos de <see cref="Analyze"/>:
/// <list type="number">
///   <item>Remove a média do sinal (o nível contínuo do eletrodo não é atividade cerebral).</item>
///   <item>Multiplica pela janela de Hann, que suaviza as bordas da época e evita que a energia de
///         uma frequência "vaze" para as vizinhas (vazamento espectral).</item>
///   <item>Aplica a FFT (MathNet.Numerics).</item>
///   <item>Soma a potência (|X|²) dos pontos da FFT que caem em cada banda.</item>
/// </list>
/// A classe é imutável depois de criada e, por isso, pode ser compartilhada entre threads.
/// </remarks>
public sealed class SpectralAnalyzer
{
    private readonly int _samplesPerEpoch;
    private readonly double[] _window;

    // Soma dos quadrados da janela. Entra na normalização para que a potência saia em µV².
    private readonly double _windowEnergy;

    // Para cada banda, o intervalo [First, Last) de índices da FFT que ela ocupa.
    private readonly (int First, int Last)[] _bandBins;

    /// <param name="samplingRateHz">Taxa de amostragem do sinal, em Hz.</param>
    /// <param name="samplesPerEpoch">Número de amostras de uma época.</param>
    public SpectralAnalyzer(
        int samplingRateHz = RecordingFormat.SamplingRateHz,
        int samplesPerEpoch = RecordingFormat.SamplesPerEpoch)
    {
        ArgumentOutOfRangeException.ThrowIfLessThanOrEqual(samplingRateHz, 0);
        ArgumentOutOfRangeException.ThrowIfLessThanOrEqual(samplesPerEpoch, 0);
        if (EegBands.AnalysisHighHz > samplingRateHz / 2.0)
        {
            // Teorema de Nyquist: só é possível ver frequências até metade da taxa de amostragem.
            throw new ArgumentException(
                $"A taxa de {samplingRateHz} Hz não permite analisar até {EegBands.AnalysisHighHz} Hz.",
                nameof(samplingRateHz));
        }

        _samplesPerEpoch = samplesPerEpoch;

        // Janela de Hann periódica: w[n] = 0,5 - 0,5 cos(2πn / N). É a versão indicada para análise espectral.
        _window = new double[samplesPerEpoch];
        for (int n = 0; n < samplesPerEpoch; n++)
        {
            _window[n] = 0.5 - 0.5 * Math.Cos(2.0 * Math.PI * n / samplesPerEpoch);
            _windowEnergy += _window[n] * _window[n];
        }

        _bandBins = EegBands.All
            .Select(band => (
                First: FrequencyToBin(band.LowHz, samplingRateHz, samplesPerEpoch),
                Last: FrequencyToBin(band.HighHz, samplingRateHz, samplesPerEpoch)))
            .ToArray();
    }

    /// <summary>
    /// Calcula a potência de cada banda para uma época de EEG.
    /// </summary>
    /// <param name="samples">Amostras da época, em microvolts. Deve ter exatamente o tamanho configurado.</param>
    /// <exception cref="ArgumentException">Se o número de amostras for diferente do esperado.</exception>
    public BandPowers Analyze(ReadOnlySpan<double> samples)
    {
        if (samples.Length != _samplesPerEpoch)
        {
            throw new ArgumentException(
                $"A época deve ter {_samplesPerEpoch} amostras, mas tem {samples.Length}.",
                nameof(samples));
        }

        // 1) Média do sinal, para removê-la a seguir.
        double mean = 0;
        foreach (double sample in samples)
        {
            mean += sample;
        }
        mean /= samples.Length;

        // 2) Sem a média e com a janela de Hann. A FFT do MathNet trabalha com números complexos.
        var spectrum = new Complex[_samplesPerEpoch];
        for (int n = 0; n < _samplesPerEpoch; n++)
        {
            spectrum[n] = new Complex((samples[n] - mean) * _window[n], 0.0);
        }

        // 3) FFT. NoScaling mantém os valores brutos; a normalização é feita abaixo.
        Fourier.Forward(spectrum, FourierOptions.NoScaling);

        // 4) Potência por banda. Como o sinal é real, o espectro é simétrico e só usamos a metade
        //    positiva; o fator 2 devolve a energia da metade descartada. Com este fator, uma senoide
        //    de amplitude A resulta em potência A²/2 (µV²).
        double scale = 2.0 / (_samplesPerEpoch * _windowEnergy);
        var bandPower = new double[_bandBins.Length];
        for (int b = 0; b < _bandBins.Length; b++)
        {
            (int first, int last) = _bandBins[b];
            double sum = 0;
            for (int k = first; k < last; k++)
            {
                double re = spectrum[k].Real;
                double im = spectrum[k].Imaginary;
                sum += re * re + im * im;
            }
            bandPower[b] = sum * scale;
        }

        double total = bandPower.Sum();

        // Sinal totalmente plano (por exemplo, eletrodo desconectado): não há o que dividir.
        if (total <= 0)
        {
            return new BandPowers(0, 0, 0, 0, 0, 0);
        }

        return new BandPowers(
            Delta: bandPower[0] / total,
            Theta: bandPower[1] / total,
            Alpha: bandPower[2] / total,
            Sigma: bandPower[3] / total,
            Beta: bandPower[4] / total,
            TotalPower: total);
    }

    /// <summary>
    /// Converte uma frequência em Hz para o índice correspondente da FFT.
    /// A resolução da FFT é samplingRate / samples (para 30 s, 1/30 Hz); o índice k representa k * resolução Hz.
    /// </summary>
    private static int FrequencyToBin(double frequencyHz, int samplingRateHz, int samplesPerEpoch)
    {
        // O pequeno desconto (1e-9) evita que um erro de arredondamento empurre um valor
        // exato (ex.: 15,000000000000002) para o índice seguinte.
        return (int)Math.Ceiling(frequencyHz * samplesPerEpoch / samplingRateHz - 1e-9);
    }
}
