using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using NeuroGuard.Api.Data;
using NeuroGuard.Core.Classification;
using NeuroGuard.Core.Domain;

namespace NeuroGuard.Tests;

/// <summary>
/// Sobe a API de verdade, dentro do teste, mas com:
/// dados falsos em uma pasta temporária, um modelo pequeno e um banco em memória (no lugar do PostgreSQL).
/// </summary>
public sealed class ApiFactory : WebApplicationFactory<Program>
{
    private readonly FakeProcessedData _data = new();
    private readonly string _modelPath = Path.Combine(Path.GetTempPath(), $"neuroguard-model-{Guid.NewGuid():N}.json");
    private readonly string _databaseName = Guid.NewGuid().ToString("N");

    public ApiFactory()
    {
        // R1 tem 5 épocas e termina em instantes (velocidade alta). LONG existe para testar o encerramento.
        _data.AddRecording("fake-set", "R1", "W", "N1", "N2", "N3", "R");
        _data.AddRecording("fake-set", "LONG", "W", "N1", "N2");
        CreateTinyModel().Save(_modelPath);
    }

    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        builder.ConfigureAppConfiguration((_, configuration) => configuration.AddInMemoryCollection(
            new Dictionary<string, string?>
            {
                ["Data:ProcessedDirectory"] = _data.Root,
                ["Model:Path"] = _modelPath,
                ["ConnectionStrings:Default"] = "Host=nao-usado-nos-testes",
            }));

        builder.ConfigureServices(services =>
        {
            // Troca o PostgreSQL por um banco em memória.
            ServiceDescriptor? original = services.SingleOrDefault(
                d => d.ServiceType == typeof(DbContextOptions<NeuroGuardDbContext>));
            if (original is not null)
            {
                services.Remove(original);
            }
            services.AddDbContext<NeuroGuardDbContext>(options => options.UseInMemoryDatabase(_databaseName));
        });
    }

    protected override void Dispose(bool disposing)
    {
        base.Dispose(disposing); // Desliga a API (e as sessões) antes de apagar os arquivos.
        if (disposing)
        {
            _data.Dispose();
            File.Delete(_modelPath);
        }
    }

    /// <summary>Modelo mínimo: cada estágio é dominado por uma banda. O resultado das previsões não importa nestes testes.</summary>
    private static LdaModel CreateTinyModel()
    {
        var random = new Random(5);
        var samples = new List<LabeledFeatures>();
        foreach (SleepStage stage in SleepStageExtensions.All)
        {
            for (int i = 0; i < 20; i++)
            {
                var features = new double[FeatureExtractor.FeatureCount];
                for (int f = 0; f < features.Length; f++)
                {
                    features[f] = (f == (int)stage ? 4.0 : 0.0) + 0.3 * (random.NextDouble() - 0.5);
                }
                samples.Add(new LabeledFeatures(features, stage));
            }
        }
        return LdaTrainer.Train(samples, description: "modelo de teste");
    }
}
