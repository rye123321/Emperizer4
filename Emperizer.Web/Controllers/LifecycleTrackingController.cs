// ───────────────────────────────────────────────────────────────────────────────
// LifecycleTrackingController.cs  (full replace)
// Provides tracking-phase lifecycle actions + FORCE endpoints for dev testing.
// ───────────────────────────────────────────────────────────────────────────────
using Emperizer.Data;
using Emperizer.Data.Models;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using System;
using System.Threading;
using System.Threading.Tasks;

namespace Emperizer.Web.Controllers
{
    [ApiController]
    [Route("api/lifecycle/tracking")]
    public class LifecycleTrackingController : ControllerBase
    {
        private readonly EmperizerDbContext _db;

        private readonly ILogger<LifecycleTrackingController> _log;

        public LifecycleTrackingController(EmperizerDbContext db,
                                           ILogger<LifecycleTrackingController> log)
        {
            _db = db;
            _log = log;
        }

        // =========================================================================
        // STANDARD PROMOTION (Tracking -> Active) — tracking-scope endpoint
        // Final URL after Change 1: /api/lifecycle/tracking/activate
        [HttpPost("activate")]
        public async Task<IActionResult> PromoteTrackingToActive([FromBody] PromoteRequest req, CancellationToken ct)

        {
            if (req == null || req.Id <= 0)
                return BadRequest("Missing or invalid id.");

            var a = await _db.Alerts.FirstOrDefaultAsync(x => x.Id == req.Id, ct);
            if (a == null)
                return NotFound($"Alert {req.Id} not found.");

            // Expect current state to be Tracking before promoting to Active
            if (!string.Equals(a.State, AlertStates.Tracking, StringComparison.OrdinalIgnoreCase))
                return BadRequest($"Expected state '{AlertStates.Tracking}', actual '{a.State}'.");

            // TODO: your real price/buffer checks here (existing logic)
            // For example: validate req.Bid/req.Ask relative to a.AlertPrice

            a.State = AlertStates.Active;
            a.UpdatedAt = DateTime.UtcNow;
            await _db.SaveChangesAsync(ct);

            _log.LogInformation("Promotion tracking->active alertId={Id} symbol={Symbol} dir={Dir} at={WhenUtc}",
                a.Id, a.Symbol, a.Direction, DateTime.UtcNow);

            return Ok(new
            {
                ok = true,
                promoted = "tracking->active",
                alertId = a.Id,
                newState = a.State
            });
        }

        // =========================================================================
        // ==================== FORCE PROMOTIONS (TEST/ADMIN) ======================
        // Completely bypass price gates to verify DB/state flow. Use only in dev.
        // =========================================================================

        // POST /api/lifecycle/force/new-to-tracking
        // Body: { "id": 123 }
        [HttpPost("force/new-to-tracking")]
        public async Task<IActionResult> ForceNewToTracking([FromBody] IdOnly req, CancellationToken ct)
        {
            if (req is null || req.Id <= 0)
                return BadRequest("Missing id.");

            var a = await _db.Alerts.FirstOrDefaultAsync(x => x.Id == req.Id, ct);
            if (a == null)
                return NotFound($"Alert {req.Id} not found.");

            if (!string.Equals(a.State, AlertStates.New, StringComparison.OrdinalIgnoreCase))
                return BadRequest($"Expected '{AlertStates.New}', actual '{a.State}'.");

            a.State = AlertStates.Tracking;
            a.UpdatedAt = DateTime.UtcNow;
            await _db.SaveChangesAsync(ct);

            _log.LogWarning("FORCE new->tracking alertId={Id} symbol={Symbol} dir={Dir} at={WhenUtc}",
                a.Id, a.Symbol, a.Direction, DateTime.UtcNow);

            return Ok(new { forced = true, promoted = "new->tracking", alertId = a.Id, newState = a.State });
        }

        // POST /api/lifecycle/force/tracking-to-active
        // Body: { "id": 123 }
        [HttpPost("force/tracking-to-active")]
        public async Task<IActionResult> ForceTrackingToActive([FromBody] IdOnly req, CancellationToken ct)
        {
            if (req is null || req.Id <= 0)
                return BadRequest("Missing id.");

            var a = await _db.Alerts.FirstOrDefaultAsync(x => x.Id == req.Id, ct);
            if (a == null)
                return NotFound($"Alert {req.Id} not found.");

            if (!string.Equals(a.State, AlertStates.Tracking, StringComparison.OrdinalIgnoreCase))
                return BadRequest($"Expected '{AlertStates.Tracking}', actual '{a.State}'.");

            a.State = AlertStates.Active;
            a.UpdatedAt = DateTime.UtcNow;
            await _db.SaveChangesAsync(ct);

            _log.LogWarning("FORCE tracking->active alertId={Id} symbol={Symbol} dir={Dir} at={WhenUtc}",
                a.Id, a.Symbol, a.Direction, DateTime.UtcNow);

            return Ok(new { forced = true, promoted = "tracking->active", alertId = a.Id, newState = a.State });
        }

        // =========================================================================
        // Request DTOs
        // =========================================================================
        public sealed class IdOnly
        {
            public int Id { get; set; }
        }

        public sealed class PromoteRequest
        {
            public int Id { get; set; }
            public decimal Bid { get; set; }
            public decimal Ask { get; set; }
        }
    }

    // =========================================================================
    // AlertStates constants are assumed to exist in your project.
    // If they don't, you can uncomment this shim to compile quickly.
    // =========================================================================
    /*
    internal static class AlertStates
    {
        public const string New = "New";
        public const string Tracking = "Tracking";
        public const string Active = "Active";
    }
    */
}
