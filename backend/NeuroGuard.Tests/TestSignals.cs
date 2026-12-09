namespace NeuroGuard.Tests;

/// <summary>
/// Gera sinais sintéticos para os testes. Como a resposta correta de uma senoide é conhecida
/// de antemão, ela serve para verificar o código sem depender de dados reais.
/// </summary>
internal static class TestSignals
{
    /// <summary>
    /// Gera uma época com a soma de senoides.
    /// </summary>
    /// <param name="components">Pares (frequência em Hz, amplitude em µV).</param>
    /// <param name="offset">Nível contínuo somado ao sinal, em µV.</param>
    /// <param name="samplingRateHz">Taxa de amostragem, em Hz.</param>
    /// <param name="seconds">Duração, em segundos.</param>
    public static double[] Sines(
        IEnumerable<(double FrequencyHz, double Amplitude)> components,
        double offset = 0,
        int samplingRateHz = 100,
        int seconds = 30)
    {
        var parts = components.ToArray();
        var samples = new double[samplingRateHz * seconds];
        for (int n = 0; n < samples.Length; n++)
        {
            double t = (double)n / samplingRateHz;
            double value = offset;
            foreach (var (frequency, amplitude) in parts)
            {
                value += amplitude * Math.Sin(2.0 * Math.PI * frequency * t);
            }
            samples[n] = value;
        }
        return samples;
    }

    /// <summary>Atalho para uma única senoide.</summary>
    public static double[] Sine(double frequencyHz, double amplitude = 50, double offset = 0) =>
        Sines([(frequencyHz, amplitude)], offset);

    /// <summary>Ruído branco reproduzível (mesma semente, mesmos números).</summary>
    public static double[] Noise(int seed = 42, int length = 3000, double scale = 20)
    {
        var random = new Random(seed);
        var samples = new double[length];
        for (int n = 0; n < length; n++)
        {
            samples[n] = (random.NextDouble() - 0.5) * 2 * scale;
        }
        return samples;
    }
}
