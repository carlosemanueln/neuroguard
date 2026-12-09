using System.Collections.Concurrent;
using System.Diagnostics;
using Microsoft.EntityFrameworkCore;
using NeuroGuard.Api.Data;
using NeuroGuard.Core.Classification;
using NeuroGuard.Core.Data;
using NeuroGuard.Core.Domain;
using NeuroGuard.Core.Signal;

namespace NeuroGuard.Api.Services;

/// <summary>
/// Último trecho de sinal processado de uma sessão, usado para desenhar o gráfico ao vivo.
/// </summary>
/// <param name="SessionId">Sessão a que pertence.</param>
/// <param name="EpochIndex">Época a que o trecho se refere.</param>
/// <param name="SamplingRateHz">Taxa de amostragem de <paramref name="Samples"/>, em Hz.</param>
/// <param name="Samples">Amostras da época, em µV, já reduzidas para exibição.</param>
public sealed record LiveSnapshot(int SessionId, int EpochIndex, int SamplingRateHz, double[] Samples);

/// <summary>
/// Simulador do fluxo de EEG. Reproduz uma gravação como se o sinal chegasse ao vivo de um sensor.
/// </summary>
/// <remarks>
/// <para>
/// Cada sessão roda em segundo plano. A cada "época" (30 s de sinal) ela: lê as amostras,
/// faz a análise espectral (FFT), classifica o estágio, grava o resultado no banco e espera
/// até a próxima época "chegar".
/// </para>
/// <para>
/// A espera é de <c>30 s / SpeedFactor</c>. Com velocidade 1 o sistema trabalha em tempo real;
/// com velocidade 30, uma época por segundo (bom para demonstrações).
/// </para>
/// <para>
/// A classe é registrada como singleton: uma única instância controla todas as sessões ativas.
/// </para>
/// </remarks>
public sealed class SessionRunner : IHostedService
{
    /// <summary>Menor velocidade aceita (1 = tempo real).</summary>
    public const double MinSpeedFactor = 1;

    /// <summary>Maior velocidade aceita.</summary>
    public const double MaxSpeedFactor = 1000;

    // O gráfico ao vivo recebe 1 amostra a cada 4 (100 Hz -> 25 Hz): 750 pontos por época bastam para desenhar.
    private const int DisplayDecimation = 4;

    private sealed class ActiveSession(CancellationTokenSource cancellation)
    {
        public CancellationTokenSource Cancellation { get; } = cancellation;

        public Task Task { get; set; } = Task.CompletedTask;
    }

    private readonly IServiceScopeFactory _scopeFactory;
    private readonly ProcessedDataCatalog _catalog;
    private readonly SpectralAnalyzer _analyzer;
    private readonly LdaModel _model;
    private readonly LdaClassifier _classifier;
    private readonly ILogger<SessionRunner> _logger;

    private readonly ConcurrentDictionary<int, ActiveSession> _active = new();
    private readonly ConcurrentDictionary<int, LiveSnapshot> _live = new();
    private readonly CancellationTokenSource _shutdown = new();

    public SessionRunner(
        IServiceScopeFactory scopeFactory,
        ProcessedDataCatalog catalog,
        SpectralAnalyzer analyzer,
        LdaModel model,
        ILogger<SessionRunner> logger)
    {
        _scopeFactory = scopeFactory;
        _catalog = catalog;
        _analyzer = analyzer;
        _model = model;
        _classifier = new LdaClassifier(model);
        _logger = logger;
    }

    /// <summary>
    /// Cria uma sessão no banco e começa a processá-la em segundo plano.
    /// </summary>
    /// <exception cref="KeyNotFoundException">Se a gravação não existir.</exception>
    /// <exception cref="ArgumentOutOfRangeException">Se a velocidade estiver fora dos limites.</exception>
    public async Task<MonitoringSession> StartSessionAsync(string recordingCode, double speedFactor, CancellationToken cancellationToken)
    {
        if (speedFactor is < MinSpeedFactor or > MaxSpeedFactor || double.IsNaN(speedFactor))
        {
            throw new ArgumentOutOfRangeException(
                nameof(speedFactor), speedFactor, $"A velocidade deve estar entre {MinSpeedFactor} e {MaxSpeedFactor}.");
        }

        ProcessedRecording recording = _catalog.Find(recordingCode)
            ?? throw new KeyNotFoundException($"Gravação '{recordingCode}' não encontrada.");

        MonitoringSession session;
        await using (AsyncServiceScope scope = _scopeFactory.CreateAsyncScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<NeuroGuardDbContext>();
            session = new MonitoringSession
            {
                RecordingCode = recording.Id,
                SpeedFactor = speedFactor,
                Status = SessionStatus.Running,
                TotalEpochs = recording.EpochCount,
                StartedAtUtc = DateTime.UtcNow,
                ModelDescription = _model.Description,
            };
            db.Sessions.Add(session);
            await db.SaveChangesAsync(cancellationToken);
        }

        // Registra a sessão ANTES de iniciar a tarefa, para que ela sempre possa se remover ao terminar.
        var active = new ActiveSession(CancellationTokenSource.CreateLinkedTokenSource(_shutdown.Token));
        _active[session.Id] = active;
        active.Task = Task.Run(() => RunAsync(session.Id, recording, speedFactor, active.Cancellation.Token));

        return session;
    }

    /// <summary>Pede o encerramento de uma sessão em andamento. Devolve false se ela não estiver rodando.</summary>
    public bool StopSession(int sessionId)
    {
        if (!_active.TryGetValue(sessionId, out ActiveSession? active))
        {
            return false;
        }
        active.Cancellation.Cancel();
        return true;
    }

    /// <summary>Indica se a sessão está processando neste momento.</summary>
    public bool IsRunning(int sessionId) => _active.ContainsKey(sessionId);

    /// <summary>Último trecho de sinal processado da sessão, ou null se ainda não houver.</summary>
    public LiveSnapshot? GetLive(int sessionId) => _live.GetValueOrDefault(sessionId);

    // ------------------------------------------------------------------
    // Laço principal de uma sessão
    // ------------------------------------------------------------------

    private async Task RunAsync(int sessionId, ProcessedRecording recording, double speedFactor, CancellationToken cancellation)
    {
        SessionStatus finalStatus = SessionStatus.Completed;
        string? error = null;

        try
        {
            await using AsyncServiceScope scope = _scopeFactory.CreateAsyncScope();
            var db = scope.ServiceProvider.GetRequiredService<NeuroGuardDbContext>();
            MonitoringSession session = await db.Sessions.SingleAsync(s => s.Id == sessionId, cancellation);

            TimeSpan epochInterval = TimeSpan.FromSeconds(RecordingFormat.EpochSeconds / speedFactor);
            var clock = Stopwatch.StartNew();
            int processed = 0;

            foreach (LabeledEpoch epoch in recording.ReadLabeledEpochs())
            {
                cancellation.ThrowIfCancellationRequested();

                // 1) Análise espectral (FFT) e 2) classificação do estágio.
                BandPowers powers = _analyzer.Analyze(epoch.Samples);
                StagePrediction prediction = _classifier.Classify(powers);

                // 3) Grava o resultado. Depois de salvar, o objeto é "solto" do rastreamento do EF
                //    para a memória não crescer a cada época.
                EpochResult row = BuildResult(sessionId, epoch, powers, prediction);
                db.EpochResults.Add(row);
                processed++;
                session.ProcessedEpochs = processed;
                await db.SaveChangesAsync(cancellation);
                db.Entry(row).State = EntityState.Detached;

                // 4) Disponibiliza o sinal para o gráfico ao vivo.
                _live[sessionId] = new LiveSnapshot(
                    sessionId, epoch.Index, RecordingFormat.SamplingRateHz / DisplayDecimation,
                    Decimate(epoch.Samples, DisplayDecimation));

                // 5) Espera a próxima época "chegar". O prazo é calculado a partir do início da sessão
                //    (e não "esperar X depois de cada época") para que o tempo de processamento não se acumule.
                TimeSpan wait = (epochInterval * processed) - clock.Elapsed;
                if (wait > TimeSpan.Zero)
                {
                    await Task.Delay(wait, cancellation);
                }
            }
        }
        catch (OperationCanceledException)
        {
            finalStatus = _shutdown.IsCancellationRequested ? SessionStatus.Interrupted : SessionStatus.Stopped;
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "A sessão {SessionId} falhou.", sessionId);
            finalStatus = SessionStatus.Failed;
            error = ex.Message;
        }
        finally
        {
            await FinishAsync(sessionId, finalStatus, error);
            _active.TryRemove(sessionId, out _);
        }
    }

    private static EpochResult BuildResult(int sessionId, LabeledEpoch epoch, BandPowers powers, StagePrediction prediction) => new()
    {
        SessionId = sessionId,
        EpochIndex = epoch.Index,
        TrueStage = epoch.TrueStage,
        PredictedStage = prediction.Stage,
        Confidence = prediction.Confidence,
        DeltaPower = powers.Delta,
        ThetaPower = powers.Theta,
        AlphaPower = powers.Alpha,
        SigmaPower = powers.Sigma,
        BetaPower = powers.Beta,
        TotalPower = powers.TotalPower,
        ProbabilityWake = prediction.Probabilities[SleepStage.Wake],
        ProbabilityN1 = prediction.Probabilities[SleepStage.N1],
        ProbabilityN2 = prediction.Probabilities[SleepStage.N2],
        ProbabilityN3 = prediction.Probabilities[SleepStage.N3],
        ProbabilityRem = prediction.Probabilities[SleepStage.Rem],
        ProcessedAtUtc = DateTime.UtcNow,
    };

    /// <summary>Reduz a taxa do sinal fazendo a média de cada grupo de amostras. Só para exibição.</summary>
    private static double[] Decimate(double[] samples, int factor)
    {
        var reduced = new double[samples.Length / factor];
        for (int i = 0; i < reduced.Length; i++)
        {
            double sum = 0;
            for (int j = 0; j < factor; j++)
            {
                sum += samples[i * factor + j];
            }
            reduced[i] = sum / factor;
        }
        return reduced;
    }

    private async Task FinishAsync(int sessionId, SessionStatus status, string? error)
    {
        try
        {
            await using AsyncServiceScope scope = _scopeFactory.CreateAsyncScope();
            var db = scope.ServiceProvider.GetRequiredService<NeuroGuardDbContext>();
            MonitoringSession? session = await db.Sessions.FindAsync(sessionId);
            if (session is null)
            {
                return; // A sessão foi apagada enquanto rodava.
            }
            session.Status = status;
            session.FinishedAtUtc = DateTime.UtcNow;
            session.Error = error is null ? null : error[..Math.Min(error.Length, 1024)];
            await db.SaveChangesAsync();
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Não foi possível registrar o término da sessão {SessionId}.", sessionId);
        }
    }

    // ------------------------------------------------------------------
    // Ciclo de vida da aplicação
    // ------------------------------------------------------------------

    /// <inheritdoc />
    public Task StartAsync(CancellationToken cancellationToken) => Task.CompletedTask;

    /// <summary>Ao encerrar a aplicação, interrompe as sessões e espera cada uma registrar seu término.</summary>
    public async Task StopAsync(CancellationToken cancellationToken)
    {
        await _shutdown.CancelAsync();
        try
        {
            await Task.WhenAll(_active.Values.Select(a => a.Task)).WaitAsync(cancellationToken);
        }
        catch (OperationCanceledException)
        {
            // O prazo de encerramento acabou; as sessões restantes serão marcadas como interrompidas na próxima partida.
        }
    }
}
