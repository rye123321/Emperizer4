using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Emperizer.Data;
using Emperizer.Data.Models; // AlertStates

namespace Emperizer.Web.Controllers
{
    [ApiController]
    [Route("api/lifecycle")]
    public class LifecycleController : ControllerBase
    {
        private readonly EmperizerDbContext _db;

        public LifecycleController(EmperizerDbContext db)
        {
            _db = db;
        }

        /// <summary>
        /// Read-only snapshot of alerts by state. No writes.
        /// </summary>
        [HttpGet("summary")]
        public async Task<IActionResult> GetSummary(CancellationToken ct)
        {
            var total = await _db.Alerts.AsNoTracking().CountAsync(ct);

            var byState = await _db.Alerts.AsNoTracking()
                .GroupBy(a => a.State)
                .Select(g => new { state = g.Key, count = g.Count() })
                .ToListAsync(ct);

            var sampleNew = await _db.Alerts.AsNoTracking()
                .Where(a => a.State == AlertStates.New)
                .OrderByDescending(a => a.CreatedAt)
                .Select(a => a.Id)
                .Take(5)
                .ToListAsync(ct);

            var sampleTracking = await _db.Alerts.AsNoTracking()
                .Where(a => a.State == AlertStates.Tracking)
                .OrderByDescending(a => a.CreatedAt)
                .Select(a => a.Id)
                .Take(5)
                .ToListAsync(ct);

            return Ok(new
            {
                ok = true,
                total,
                byState,
                samples = new
                {
                    New = sampleNew,
                    Tracking = sampleTracking
                }
            });
        }

        // ---------- NEW: single-alert state probe ----------
        // GET /api/lifecycle/state/6
        [HttpGet("state/{id:int}")]
        public async Task<IActionResult> GetState(int id, CancellationToken ct)
        {
            var a = await _db.Alerts.AsNoTracking()
                .Where(x => x.Id == id)
                .Select(x => new
                {
                    x.Id,
                    x.Symbol,
                    x.Direction,
                    x.State,
                    x.AlertPrice,
                    x.TargetPrice,
                    x.PhantomStop,
                    x.CreatedAt,
                    x.ExitPrice,
                    x.ExitReason,
                    x.ExitedAt
                })
                .FirstOrDefaultAsync(ct);

            if (a is null) return NotFound(new { ok = false, id, error = "not-found" });
            return Ok(new { ok = true, alert = a });
        }
    }
}
