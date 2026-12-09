using System.Net;
using System.Net.Http.Json;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging.Abstractions;
using NeuroGuard.Api.Contracts;
using NeuroGuard.Api.Data;
using NeuroGuard.Api.Services;
using NeuroGuard.Core.Data;
using NeuroGuard.Core.Domain;
using NeuroGuard.Core.Evaluation;

namespace NeuroGuard.Tests;

public class ApiTests(ApiFactory factory) : IClassFixture<ApiFactory>
{
    private readonly HttpClient _client = factory.CreateClient();

    // ------------------------------------------------------------------
    // Auxiliares
    // ------------------------------------------------------------------

    private async Task<SessionDto> StartSessionAsync(string code, double speed)
    {
        HttpResponseMessage response = await _client.PostAsJsonAsync("/api/sessions", new StartSessionRequest(code, speed));
        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        return (await response.Content.ReadFromJsonAsync<SessionDto>())!;
    }

    /// <summary>Consulta a sessão repetidamente até ela atingir o status esperado (ou o tempo acabar).</summary>
    private async Task<SessionDto> WaitForStatusAsync(int sessionId, string expectedStatus, int timeoutSeconds = 20)
    {
        DateTime deadline = DateTime.UtcNow.AddSeconds(timeoutSeconds);
        SessionDto? session = null;
        while (DateTime.UtcNow < deadline)
        {
            session = await _client.GetFromJsonAsync<SessionDto>($"/api/sessions/{sessionId}");
            if (session!.Status == expectedStatus)
            {
                return session;
            }
            await Task.Delay(50);
        }
        throw new Xunit.Sdk.XunitException($"A sessão {sessionId} não chegou a '{expectedStatus}'; status atual: '{session?.Status}'.");
    }

    // ------------------------------------------------------------------
    // Testes
    // ------------------------------------------------------------------

    [Fact]
    public async Task Recordings_ListsTheCatalogLoadedAtStartup()
    {
        var recordings = await _client.GetFromJsonAsync<List<RecordingDto>>("/api/recordings");

        Assert.NotNull(recordings);
        Assert.Contains(recordings, r => r.Code == "R1" && r.EpochCount == 5 && r.Dataset == "fake-set");
        Assert.Contains(recordings, r => r.Code == "LONG" && r.EpochCount == 3);
    }

    [Fact]
    public async Task Session_RunsToCompletion_AndStoresEveryEpoch()
    {
        SessionDto started = await StartSessionAsync("R1", speed: 1000);
        Assert.Equal("fake-set", started.Dataset);
        Assert.Equal("modelo de teste", started.ModelDescription);

        SessionDto finished = await WaitForStatusAsync(started.Id, "Completed");

        Assert.Equal(5, finished.ProcessedEpochs);
        Assert.NotNull(finished.FinishedAtUtc);

        var epochs = await _client.GetFromJsonAsync<List<EpochResultDto>>($"/api/sessions/{started.Id}/epochs");
        Assert.Equal([0, 1, 2, 3, 4], epochs!.Select(e => e.EpochIndex));
        Assert.Equal(["W", "N1", "N2", "N3", "R"], epochs!.Select(e => e.TrueStage));

        // Cada época tem bandas e probabilidades coerentes.
        Assert.All(epochs!, e =>
        {
            Assert.Equal(1.0, e.Probabilities.Values.Sum(), precision: 6);
            double bandSum = e.Bands.Delta + e.Bands.Theta + e.Bands.Alpha + e.Bands.Sigma + e.Bands.Beta;
            Assert.Equal(1.0, bandSum, precision: 6);
            Assert.Equal(e.Probabilities[e.PredictedStage], e.Confidence, precision: 9);
        });
    }

    [Fact]
    public async Task Epochs_After_ReturnsOnlyNewerEpochs()
    {
        SessionDto started = await StartSessionAsync("R1", speed: 1000);
        await WaitForStatusAsync(started.Id, "Completed");

        var epochs = await _client.GetFromJsonAsync<List<EpochResultDto>>($"/api/sessions/{started.Id}/epochs?after=2");

        Assert.Equal([3, 4], epochs!.Select(e => e.EpochIndex));
    }

    [Fact]
    public async Task Summary_MatchesTheStoredEpochs()
    {
        SessionDto started = await StartSessionAsync("R1", speed: 1000);
        await WaitForStatusAsync(started.Id, "Completed");

        var epochs = (await _client.GetFromJsonAsync<List<EpochResultDto>>($"/api/sessions/{started.Id}/epochs"))!;
        var report = (await _client.GetFromJsonAsync<ClassificationReport>($"/api/sessions/{started.Id}/summary"))!;

        // Recalcula a resposta esperada a partir dos próprios resultados guardados.
        var expected = new ConfusionMatrix();
        foreach (EpochResultDto e in epochs)
        {
            expected.Add(SleepStageExtensions.ParseCode(e.TrueStage), SleepStageExtensions.ParseCode(e.PredictedStage));
        }

        Assert.Equal(5, report.Epochs);
        Assert.Equal(expected.Accuracy, report.Accuracy, precision: 9);
        Assert.Equal(expected.CohenKappa, report.Kappa, precision: 9);
        Assert.Equal(expected.ToArray(), report.Matrix);
    }

    [Fact]
    public async Task Live_ReturnsTheSignalOfTheLatestEpoch()
    {
        SessionDto started = await StartSessionAsync("R1", speed: 1000);
        await WaitForStatusAsync(started.Id, "Completed");

        var live = await _client.GetFromJsonAsync<LiveSignalDto>($"/api/sessions/{started.Id}/live");

        Assert.Equal(4, live!.EpochIndex);
        Assert.Equal(25, live.SamplingRateHz);
        Assert.Equal(750, live.Samples.Length); // 30 s a 25 Hz
    }

    [Fact]
    public async Task Stop_EndsARunningSession()
    {
        // Velocidade 1 = tempo real: depois da 1ª época, a sessão espera 30 s pela próxima, ou seja, continua "Running".
        SessionDto started = await StartSessionAsync("LONG", speed: 1);

        HttpResponseMessage stop = await _client.PostAsync($"/api/sessions/{started.Id}/stop", content: null);
        Assert.Equal(HttpStatusCode.Accepted, stop.StatusCode);

        SessionDto stopped = await WaitForStatusAsync(started.Id, "Stopped");
        Assert.True(stopped.ProcessedEpochs < 3);

        // Parar de novo uma sessão que já terminou é um conflito.
        HttpResponseMessage again = await _client.PostAsync($"/api/sessions/{started.Id}/stop", content: null);
        Assert.Equal(HttpStatusCode.Conflict, again.StatusCode);
    }

    [Fact]
    public async Task Delete_RemovesAFinishedSession()
    {
        SessionDto started = await StartSessionAsync("R1", speed: 1000);
        await WaitForStatusAsync(started.Id, "Completed");

        HttpResponseMessage delete = await _client.DeleteAsync($"/api/sessions/{started.Id}");

        Assert.Equal(HttpStatusCode.NoContent, delete.StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await _client.GetAsync($"/api/sessions/{started.Id}")).StatusCode);
    }

    [Fact]
    public async Task Sessions_AreListedNewestFirst()
    {
        SessionDto first = await StartSessionAsync("R1", speed: 1000);
        await Task.Delay(20);
        SessionDto second = await StartSessionAsync("R1", speed: 1000);

        var sessions = (await _client.GetFromJsonAsync<List<SessionDto>>("/api/sessions"))!;

        Assert.True(sessions.FindIndex(s => s.Id == second.Id) < sessions.FindIndex(s => s.Id == first.Id));
    }

    [Theory]
    [InlineData("NAO-EXISTE", 30, HttpStatusCode.NotFound)]
    [InlineData("", 30, HttpStatusCode.BadRequest)]
    [InlineData("R1", 0.5, HttpStatusCode.BadRequest)]
    [InlineData("R1", 5000, HttpStatusCode.BadRequest)]
    public async Task Start_WithInvalidInput_ReturnsAnError(string code, double speed, HttpStatusCode expected)
    {
        HttpResponseMessage response = await _client.PostAsJsonAsync("/api/sessions", new StartSessionRequest(code, speed));

        Assert.Equal(expected, response.StatusCode);
    }

    [Fact]
    public async Task UnknownSession_ReturnsNotFound_OnEveryEndpoint()
    {
        Assert.Equal(HttpStatusCode.NotFound, (await _client.GetAsync("/api/sessions/99999")).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await _client.GetAsync("/api/sessions/99999/epochs")).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await _client.GetAsync("/api/sessions/99999/live")).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await _client.GetAsync("/api/sessions/99999/summary")).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await _client.PostAsync("/api/sessions/99999/stop", null)).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await _client.DeleteAsync("/api/sessions/99999")).StatusCode);
    }
}

public class StartupInitializerTests
{
    [Fact]
    public async Task Start_MarksLeftoverRunningSessionsAsInterrupted_AndSyncsTheCatalog()
    {
        using var data = new FakeProcessedData();
        data.AddRecording("fake-set", "R1", "W", "N1");

        var services = new ServiceCollection();
        string databaseName = Guid.NewGuid().ToString("N");
        services.AddDbContext<NeuroGuardDbContext>(o => o.UseInMemoryDatabase(databaseName));
        using ServiceProvider provider = services.BuildServiceProvider();

        // Estado "deixado" por uma execução anterior que foi fechada no meio: sessão ainda "Running".
        await using (AsyncServiceScope scope = provider.CreateAsyncScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<NeuroGuardDbContext>();
            db.Recordings.Add(new Recording { Code = "R1", Dataset = "velho", Channel = "x" });
            db.Sessions.Add(new MonitoringSession { RecordingCode = "R1", Status = SessionStatus.Running, StartedAtUtc = DateTime.UtcNow });
            await db.SaveChangesAsync();
        }

        var initializer = new StartupInitializer(
            provider.GetRequiredService<IServiceScopeFactory>(),
            new ProcessedDataCatalog(data.Root),
            NullLogger<StartupInitializer>.Instance);
        await initializer.StartAsync(CancellationToken.None);

        await using AsyncServiceScope check = provider.CreateAsyncScope();
        var context = check.ServiceProvider.GetRequiredService<NeuroGuardDbContext>();
        MonitoringSession session = await context.Sessions.SingleAsync();
        Assert.Equal(SessionStatus.Interrupted, session.Status);
        Assert.NotNull(session.FinishedAtUtc);

        // O catálogo foi atualizado: o conjunto "velho" virou "fake-set" e as épocas foram preenchidas.
        Recording recording = await context.Recordings.SingleAsync();
        Assert.Equal("fake-set", recording.Dataset);
        Assert.Equal(2, recording.EpochCount);
    }
}
