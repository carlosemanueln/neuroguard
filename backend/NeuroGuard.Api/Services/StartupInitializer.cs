using Microsoft.EntityFrameworkCore;
using NeuroGuard.Api.Data;
using NeuroGuard.Core.Data;

namespace NeuroGuard.Api.Services;

/// <summary>
/// Prepara o banco de dados quando a aplicação inicia.
/// </summary>
/// <remarks>
/// <list type="number">
///   <item>Cria/atualiza as tabelas (migrações do Entity Framework).</item>
///   <item>Copia o catálogo de gravações (manifest.csv) para a tabela Recording.</item>
///   <item>Marca como "Interrompida" qualquer sessão que ficou "Em andamento" porque a aplicação foi fechada.</item>
/// </list>
/// </remarks>
public sealed class StartupInitializer(
    IServiceScopeFactory scopeFactory,
    ProcessedDataCatalog catalog,
    ILogger<StartupInitializer> logger) : IHostedService
{
    public async Task StartAsync(CancellationToken cancellationToken)
    {
        await using AsyncServiceScope scope = scopeFactory.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<NeuroGuardDbContext>();

        // Bancos reais (PostgreSQL) usam migrações. Bancos em memória (testes) não suportam migrações.
        if (db.Database.IsRelational())
        {
            await db.Database.MigrateAsync(cancellationToken);
        }
        else
        {
            await db.Database.EnsureCreatedAsync(cancellationToken);
        }

        await SyncRecordingsAsync(db, cancellationToken);
        await MarkInterruptedSessionsAsync(db, cancellationToken);
    }

    public Task StopAsync(CancellationToken cancellationToken) => Task.CompletedTask;

    private async Task SyncRecordingsAsync(NeuroGuardDbContext db, CancellationToken cancellationToken)
    {
        Dictionary<string, Recording> existing = await db.Recordings.ToDictionaryAsync(r => r.Code, cancellationToken);

        foreach (ProcessedRecording source in catalog.Recordings)
        {
            if (!existing.TryGetValue(source.Id, out Recording? row))
            {
                row = new Recording { Code = source.Id };
                db.Recordings.Add(row);
            }
            row.Dataset = source.Dataset;
            row.Channel = source.Channel;
            row.SourceSamplingRateHz = source.SourceSamplingRateHz;
            row.EpochCount = source.EpochCount;
        }

        await db.SaveChangesAsync(cancellationToken);
        logger.LogInformation("Catálogo sincronizado: {Count} gravações.", catalog.Recordings.Count);
    }

    private async Task MarkInterruptedSessionsAsync(NeuroGuardDbContext db, CancellationToken cancellationToken)
    {
        List<MonitoringSession> orphans = await db.Sessions
            .Where(s => s.Status == SessionStatus.Running)
            .ToListAsync(cancellationToken);

        foreach (MonitoringSession session in orphans)
        {
            session.Status = SessionStatus.Interrupted;
            session.FinishedAtUtc = DateTime.UtcNow;
        }

        if (orphans.Count > 0)
        {
            await db.SaveChangesAsync(cancellationToken);
            logger.LogWarning("{Count} sessão(ões) que estavam em andamento foram marcadas como interrompidas.", orphans.Count);
        }
    }
}
