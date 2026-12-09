using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using NeuroGuard.Api.Contracts;
using NeuroGuard.Api.Data;
using NeuroGuard.Api.Services;
using NeuroGuard.Core.Domain;
using NeuroGuard.Core.Evaluation;

namespace NeuroGuard.Api.Controllers;

/// <summary>
/// Sessões de monitoramento: iniciar, acompanhar, encerrar e consultar resultados.
/// </summary>
[ApiController]
[Route("api/[controller]")]
public class SessionsController(NeuroGuardDbContext db, SessionRunner runner) : ControllerBase
{
    private const int DefaultEpochPageSize = 500;
    private const int MaxEpochPageSize = 2000;

    /// <summary>GET /api/sessions — todas as sessões, da mais recente para a mais antiga.</summary>
    [HttpGet]
    public async Task<ActionResult<IEnumerable<SessionDto>>> GetAll(CancellationToken cancellationToken)
    {
        List<MonitoringSession> sessions = await db.Sessions
            .AsNoTracking()
            .Include(s => s.Recording)
            .OrderByDescending(s => s.StartedAtUtc)
            .ToListAsync(cancellationToken);

        return Ok(sessions.Select(SessionDto.From));
    }

    /// <summary>GET /api/sessions/{id}</summary>
    [HttpGet("{id:int}")]
    public async Task<ActionResult<SessionDto>> Get(int id, CancellationToken cancellationToken)
    {
        MonitoringSession? session = await db.Sessions
            .AsNoTracking()
            .Include(s => s.Recording)
            .SingleOrDefaultAsync(s => s.Id == id, cancellationToken);

        return session is null ? NotFound() : Ok(SessionDto.From(session));
    }

    /// <summary>POST /api/sessions — inicia o monitoramento de uma gravação.</summary>
    [HttpPost]
    public async Task<ActionResult<SessionDto>> Start([FromBody] StartSessionRequest request, CancellationToken cancellationToken)
    {
        if (string.IsNullOrWhiteSpace(request.RecordingCode))
        {
            return Problem("Informe o código da gravação (recordingCode).", statusCode: StatusCodes.Status400BadRequest);
        }
        if (request.SpeedFactor is < SessionRunner.MinSpeedFactor or > SessionRunner.MaxSpeedFactor || double.IsNaN(request.SpeedFactor))
        {
            return Problem(
                $"A velocidade (speedFactor) deve estar entre {SessionRunner.MinSpeedFactor} e {SessionRunner.MaxSpeedFactor}.",
                statusCode: StatusCodes.Status400BadRequest);
        }

        MonitoringSession session;
        try
        {
            session = await runner.StartSessionAsync(request.RecordingCode, request.SpeedFactor, cancellationToken);
        }
        catch (KeyNotFoundException ex)
        {
            return Problem(ex.Message, statusCode: StatusCodes.Status404NotFound);
        }

        // Recarrega com a gravação incluída, para devolver também o nome do conjunto de dados.
        MonitoringSession saved = await db.Sessions
            .AsNoTracking()
            .Include(s => s.Recording)
            .SingleAsync(s => s.Id == session.Id, cancellationToken);

        return CreatedAtAction(nameof(Get), new { id = saved.Id }, SessionDto.From(saved));
    }

    /// <summary>POST /api/sessions/{id}/stop — pede o encerramento de uma sessão em andamento.</summary>
    [HttpPost("{id:int}/stop")]
    public async Task<IActionResult> Stop(int id, CancellationToken cancellationToken)
    {
        if (runner.StopSession(id))
        {
            return Accepted();
        }

        bool exists = await db.Sessions.AnyAsync(s => s.Id == id, cancellationToken);
        return exists
            ? Problem("A sessão não está em andamento.", statusCode: StatusCodes.Status409Conflict)
            : NotFound();
    }

    /// <summary>DELETE /api/sessions/{id} — apaga uma sessão terminada e todos os seus resultados.</summary>
    [HttpDelete("{id:int}")]
    public async Task<IActionResult> Delete(int id, CancellationToken cancellationToken)
    {
        if (runner.IsRunning(id))
        {
            return Problem("Encerre a sessão antes de apagá-la.", statusCode: StatusCodes.Status409Conflict);
        }

        MonitoringSession? session = await db.Sessions.SingleOrDefaultAsync(s => s.Id == id, cancellationToken);
        if (session is null)
        {
            return NotFound();
        }

        db.Sessions.Remove(session); // Os resultados são apagados em cascata.
        await db.SaveChangesAsync(cancellationToken);
        return NoContent();
    }

    /// <summary>
    /// GET /api/sessions/{id}/epochs?after=N — resultados das épocas depois da época N.
    /// O painel guarda o último índice recebido e pede só as novidades a cada segundo.
    /// </summary>
    [HttpGet("{id:int}/epochs")]
    public async Task<ActionResult<IEnumerable<EpochResultDto>>> GetEpochs(
        int id,
        [FromQuery] int after = -1,
        [FromQuery] int limit = DefaultEpochPageSize,
        CancellationToken cancellationToken = default)
    {
        if (!await db.Sessions.AnyAsync(s => s.Id == id, cancellationToken))
        {
            return NotFound();
        }

        limit = Math.Clamp(limit, 1, MaxEpochPageSize);
        List<EpochResult> epochs = await db.EpochResults
            .AsNoTracking()
            .Where(e => e.SessionId == id && e.EpochIndex > after)
            .OrderBy(e => e.EpochIndex)
            .Take(limit)
            .ToListAsync(cancellationToken);

        return Ok(epochs.Select(EpochResultDto.From));
    }

    /// <summary>
    /// GET /api/sessions/{id}/live — sinal da época mais recente, para o gráfico ao vivo.
    /// Responde 204 (sem conteúdo) enquanto nenhuma época foi processada.
    /// </summary>
    [HttpGet("{id:int}/live")]
    public async Task<ActionResult<LiveSignalDto>> GetLive(int id, CancellationToken cancellationToken)
    {
        if (!await db.Sessions.AnyAsync(s => s.Id == id, cancellationToken))
        {
            return NotFound();
        }

        LiveSnapshot? snapshot = runner.GetLive(id);
        return snapshot is null ? NoContent() : Ok(LiveSignalDto.From(snapshot));
    }

    /// <summary>
    /// GET /api/sessions/{id}/summary — quanto o sistema acertou até agora: acurácia, kappa,
    /// métricas por estágio e matriz de confusão. O cálculo é feito pelo banco (agrupamento).
    /// </summary>
    [HttpGet("{id:int}/summary")]
    public async Task<ActionResult<ClassificationReport>> GetSummary(int id, CancellationToken cancellationToken)
    {
        if (!await db.Sessions.AnyAsync(s => s.Id == id, cancellationToken))
        {
            return NotFound();
        }

        var pairs = await db.EpochResults
            .AsNoTracking()
            .Where(e => e.SessionId == id)
            .GroupBy(e => new { e.TrueStage, e.PredictedStage })
            .Select(g => new { g.Key.TrueStage, g.Key.PredictedStage, Count = g.Count() })
            .ToListAsync(cancellationToken);

        var matrix = new ConfusionMatrix();
        foreach (var pair in pairs)
        {
            matrix.Add(pair.TrueStage, pair.PredictedStage, pair.Count);
        }
        return Ok(ClassificationReport.From(matrix));
    }
}
