using GameLibrary.Core.Data;
using Microsoft.AspNetCore.Mvc;

namespace GameLibrary.Api.Controllers;

[ApiController]
[Route("health")]
public class HealthController : ControllerBase
{
    private static readonly TimeSpan DatabaseTimeout = TimeSpan.FromSeconds(10);

    // The process is up. Never touches the database, so frequent checks do not keep it awake.
    [HttpGet]
    public IActionResult Get()
    {
        return Ok(new { status = "ok", timestamp = DateTimeOffset.UtcNow });
    }

    // The API can serve requests: the database answers too (spec 039).
    [HttpGet("ready")]
    public async Task<IActionResult> Ready([FromServices] GameLibraryDbContext db, CancellationToken ct)
    {
        using var timeout = CancellationTokenSource.CreateLinkedTokenSource(ct);
        timeout.CancelAfter(DatabaseTimeout);
        bool available;
        try { available = await db.Database.CanConnectAsync(timeout.Token); }
        catch (OperationCanceledException) when (!ct.IsCancellationRequested) { available = false; }

        Response.Headers.CacheControl = "no-store";
        return available
            ? Ok(new { status = "ok" })
            : StatusCode(StatusCodes.Status503ServiceUnavailable, new { status = "unavailable" });
    }
}
