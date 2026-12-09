using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using NeuroGuard.Api.Contracts;
using NeuroGuard.Api.Data;

namespace NeuroGuard.Api.Controllers;

/// <summary>
/// Lista as gravações de EEG disponíveis para monitoramento.
/// </summary>
[ApiController]
[Route("api/[controller]")]
public class RecordingsController(NeuroGuardDbContext db) : ControllerBase
{
    /// <summary>GET /api/recordings</summary>
    [HttpGet]
    public async Task<ActionResult<IEnumerable<RecordingDto>>> GetAll(CancellationToken cancellationToken)
    {
        List<Recording> recordings = await db.Recordings
            .AsNoTracking()
            .OrderBy(r => r.Dataset)
            .ThenBy(r => r.Code)
            .ToListAsync(cancellationToken);

        return Ok(recordings.Select(RecordingDto.From));
    }
}
