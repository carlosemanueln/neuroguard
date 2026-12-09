using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Storage.ValueConversion;
using NeuroGuard.Core.Domain;

namespace NeuroGuard.Api.Data;

/// <summary>
/// Acesso ao banco de dados PostgreSQL (Entity Framework Core).
/// </summary>
/// <remarks>
/// Modelo relacional:
/// <code>
///   Recording 1 ──── N MonitoringSession 1 ──── N EpochResult
/// </code>
/// Apagar uma sessão apaga seus resultados (cascata). Uma gravação com sessões não pode ser apagada.
/// </remarks>
public class NeuroGuardDbContext(DbContextOptions<NeuroGuardDbContext> options) : DbContext(options)
{
    public DbSet<Recording> Recordings => Set<Recording>();

    public DbSet<MonitoringSession> Sessions => Set<MonitoringSession>();

    public DbSet<EpochResult> EpochResults => Set<EpochResult>();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        // No banco, os estágios aparecem como texto legível ("W", "N1", "N2", "N3", "R"),
        // os mesmos códigos usados nos arquivos CSV.
        var stageConverter = new ValueConverter<SleepStage, string>(
            stage => stage.ToCode(),
            code => SleepStageExtensions.ParseCode(code));

        modelBuilder.Entity<Recording>(entity =>
        {
            entity.HasKey(r => r.Code);
            entity.Property(r => r.Code).HasMaxLength(32);
            entity.Property(r => r.Dataset).HasMaxLength(64).IsRequired();
            entity.Property(r => r.Channel).HasMaxLength(64).IsRequired();
        });

        modelBuilder.Entity<MonitoringSession>(entity =>
        {
            entity.HasOne(s => s.Recording)
                .WithMany(r => r.Sessions)
                .HasForeignKey(s => s.RecordingCode)
                .OnDelete(DeleteBehavior.Restrict);

            // O status é gravado como texto ("Running", "Completed"...), não como número.
            entity.Property(s => s.Status).HasConversion<string>().HasMaxLength(16);
            entity.Property(s => s.ModelDescription).HasMaxLength(512);
            entity.Property(s => s.Error).HasMaxLength(1024);

            // A lista de sessões é sempre ordenada da mais recente para a mais antiga.
            entity.HasIndex(s => s.StartedAtUtc);
        });

        modelBuilder.Entity<EpochResult>(entity =>
        {
            entity.HasOne(e => e.Session)
                .WithMany(s => s.Epochs)
                .HasForeignKey(e => e.SessionId)
                .OnDelete(DeleteBehavior.Cascade);

            entity.Property(e => e.TrueStage).HasConversion(stageConverter).HasMaxLength(2);
            entity.Property(e => e.PredictedStage).HasConversion(stageConverter).HasMaxLength(2);

            // Uma época só pode aparecer uma vez por sessão. O índice também acelera a busca
            // "épocas da sessão X depois da época N", que o painel faz a cada segundo.
            entity.HasIndex(e => new { e.SessionId, e.EpochIndex }).IsUnique();
        });
    }
}
