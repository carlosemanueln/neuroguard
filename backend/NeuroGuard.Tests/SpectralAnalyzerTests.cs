using NeuroGuard.Core.Signal;

namespace NeuroGuard.Tests;

public class SpectralAnalyzerTests
{
    private readonly SpectralAnalyzer _analyzer = new();

    // ------------------------------------------------------------------
    // Cada senoide deve cair na banda correta.
    // As frequências foram escolhidas para terem número inteiro de ciclos em 30 s.
    // ------------------------------------------------------------------

    [Theory]
    [InlineData(2.0, "Delta")]
    [InlineData(6.0, "Theta")]
    [InlineData(10.0, "Alpha")]
    [InlineData(13.5, "Sigma")]
    [InlineData(20.0, "Beta")]
    public void Sine_FallsInExpectedBand(double frequencyHz, string expectedBand)
    {
        BandPowers result = _analyzer.Analyze(TestSignals.Sine(frequencyHz));

        double expected = expectedBand switch
        {
            "Delta" => result.Delta,
            "Theta" => result.Theta,
            "Alpha" => result.Alpha,
            "Sigma" => result.Sigma,
            "Beta" => result.Beta,
            _ => throw new ArgumentException(expectedBand),
        };

        // Quase toda a energia (> 95%) deve estar na banda esperada.
        Assert.True(expected > 0.95, $"{frequencyHz} Hz deveria cair em {expectedBand}, mas teve {expected:P1}.");
    }

    [Fact]
    public void Sine_TotalPower_IsAmplitudeSquaredOverTwo()
    {
        // Uma senoide de amplitude A tem potência A²/2. Para A = 50 µV, são 1250 µV².
        BandPowers result = _analyzer.Analyze(TestSignals.Sine(6.0, amplitude: 50));

        Assert.Equal(1250.0, result.TotalPower, tolerance: 12.5); // 1% de tolerância
    }

    [Fact]
    public void RelativePowers_SumToOne()
    {
        BandPowers result = _analyzer.Analyze(TestSignals.Noise());

        double sum = result.ToRelativeArray().Sum();
        Assert.Equal(1.0, sum, precision: 9);
    }

    // ------------------------------------------------------------------
    // Propriedades do pré-processamento.
    // ------------------------------------------------------------------

    [Fact]
    public void DcOffset_IsIgnored()
    {
        BandPowers without = _analyzer.Analyze(TestSignals.Sine(6.0));
        BandPowers with = _analyzer.Analyze(TestSignals.Sine(6.0, offset: 500));

        Assert.Equal(without.Theta, with.Theta, precision: 9);
        Assert.Equal(without.TotalPower, with.TotalPower, precision: 6);
    }

    [Fact]
    public void Amplitude_ChangesTotalPowerButNotRelativePowers()
    {
        BandPowers small = _analyzer.Analyze(TestSignals.Sine(10.0, amplitude: 5));
        BandPowers large = _analyzer.Analyze(TestSignals.Sine(10.0, amplitude: 50));

        Assert.Equal(small.Alpha, large.Alpha, precision: 9);
        // Amplitude 10x maior -> potência 100x maior.
        Assert.Equal(100.0, large.TotalPower / small.TotalPower, precision: 6);
    }

    [Fact]
    public void MixedSignal_BandPowerRatioMatchesAmplitudes()
    {
        // Theta com amplitude 30 e Beta com amplitude 10.
        // Potências: 30²/2 = 450 e 10²/2 = 50, logo a razão Theta/Beta deve ser 9.
        double[] signal = TestSignals.Sines([(6.0, 30), (20.0, 10)]);

        BandPowers result = _analyzer.Analyze(signal);

        Assert.Equal(9.0, result.Theta / result.Beta, tolerance: 0.3); // ~3%
    }

    [Fact]
    public void BandEdge_BelongsToUpperBand()
    {
        // 4,0 Hz é a fronteira Delta/Theta. As bandas são [baixo, alto), então o ponto central
        // da FFT em 4,0 Hz pertence à Theta. A janela de Hann espalha parte da energia (~17%)
        // para o ponto vizinho de 3,967 Hz, que é Delta.
        BandPowers result = _analyzer.Analyze(TestSignals.Sine(4.0));

        Assert.Equal(0.833, result.Theta, tolerance: 0.02);
        Assert.Equal(0.167, result.Delta, tolerance: 0.02);
    }

    [Fact]
    public void OutOfBandSignal_IsExcluded()
    {
        // 40 Hz está acima de 30 Hz, fora da faixa analisada.
        BandPowers result = _analyzer.Analyze(TestSignals.Sine(40.0));

        Assert.True(result.TotalPower < 1e-3, $"Potência dentro da faixa deveria ser ~0, mas foi {result.TotalPower}.");
    }

    // ------------------------------------------------------------------
    // Casos de borda e validação.
    // ------------------------------------------------------------------

    [Fact]
    public void FlatSignal_ReturnsZeros_WithoutNaN()
    {
        BandPowers result = _analyzer.Analyze(new double[3000]);

        Assert.All(result.ToRelativeArray(), value => Assert.Equal(0.0, value));
        Assert.Equal(0.0, result.TotalPower);
    }

    [Fact]
    public void WrongLength_Throws()
    {
        Assert.Throws<ArgumentException>(() => _analyzer.Analyze(new double[100]));
    }

    [Fact]
    public void SamplingRateTooLow_Throws()
    {
        // Com 50 Hz só se enxergam frequências até 25 Hz, mas a análise vai até 30 Hz.
        Assert.Throws<ArgumentException>(() => new SpectralAnalyzer(samplingRateHz: 50, samplesPerEpoch: 1500));
    }

    [Fact]
    public void DifferentSamplingRate_StillFindsTheBand()
    {
        var analyzer = new SpectralAnalyzer(samplingRateHz: 200, samplesPerEpoch: 6000);
        double[] signal = TestSignals.Sines([(6.0, 50)], samplingRateHz: 200);

        BandPowers result = analyzer.Analyze(signal);

        Assert.True(result.Theta > 0.95);
    }
}
