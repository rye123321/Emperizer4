using System;
using System.Linq;
using System.Threading.Tasks;
using Emperizer.Data;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace Emperizer.Web.Controllers
{
    [ApiController]
    [Route("api/lifecycle/stats")]
    public sealed class LifecycleStatsController : ControllerBase
    {
        private readonly EmperizerDbContext _db;

        public LifecycleStatsController(EmperizerDbContext db)
        {
            _db = db;
        }

        // GET /api/lifecycle/stats
        [HttpGet]
        public async Task<IActionResult> Get()
        {
            var total = await _db.Alerts.CountAsync();

            var byState = await _db.Alerts
                .GroupBy(a => a.State)
                .Select(g => new { state = g.Key, count = g.Count() })
                .ToListAsync();

            // Exited rows with timing + reasons
            var exited = await _db.Alerts
                .Where(a => a.State == "Exited")
                .Select(a => new
                {
                    a.CreatedAt,        // non-nullable DateTime
                    a.ExitedAt,         // nullable DateTime?
                    a.ExitReason,       // string?
                    a.Outcome           // string?
                })
                .ToListAsync();

            // Helper: is it a "win"?
            static bool IsWin(string? outcome, string? reason)
                => string.Equals(outcome, "Target", StringComparison.OrdinalIgnoreCase)
                   || (outcome == null && string.Equals(reason, "Target", StringComparison.OrdinalIgnoreCase));

            var wins = exited.Count(x => IsWin(x.Outcome, x.ExitReason));
            var losses = exited.Count - wins;
            var winRate = exited.Count > 0 ? (double)wins / exited.Count : 0.0;

            // Average hold in seconds: only rows with ExitedAt.HasValue
            var holds = exited
                .Where(x => x.ExitedAt.HasValue)
                .Select(x => (x.ExitedAt!.Value - x.CreatedAt).TotalSeconds)
                .ToList();

            var avgHoldSeconds = holds.Count > 0 ? holds.Average() : 0.0;

            var payload = new
            {
                total,
                byState,
                exitedCount = exited.Count,
                wins,
                losses,
                winRate,
                avgHoldSeconds
            };

            return Ok(payload);
        }
    }
}
