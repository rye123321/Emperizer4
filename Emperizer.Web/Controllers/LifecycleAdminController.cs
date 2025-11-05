using System;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using Emperizer.Data;
using Emperizer.Data.Models; // AlertStates

namespace Emperizer.Web.Controllers
{
    [ApiController]
    [Route("api/lifecycle/admin")]
    public class LifecycleAdminController : ControllerBase
    {
        private readonly EmperizerDbContext _db;
        private readonly ILogger<LifecycleAdminController>? _log;

        public LifecycleAdminController(EmperizerDbContext db, ILogger<LifecycleAdminController> log)
        {
            _db = db;
            _log = log;
        }

        // ---- shared helpers (keeps magic numbers/strings in one place) ----
        private static int ClampTake(int take) => Math.Clamp(take, 1, 200);
        private const string StateExited = "Exited";

        // ==================== PROMOTIONS ====================

        /// <summary>
        /// NEW -> TRACKING (price gate)
        /// Long:  Ask >= AlertPrice
        /// Short: Bid <= AlertPrice
        /// Body: { "id": 2, "bid": 0.90150, "ask": 0.90190 }
        /// </summary>
        [HttpPost("promote/new-to-tracking")]
        public async Task<IActionResult> PromoteNewToTracking([FromBody] PromoteRequest req, CancellationToken ct)
        {
            try
            {
                if (req is null || req.Id <= 0) return BadRequest("Missing id.");

                var a = await _db.Alerts.FirstOrDefaultAsync(x => x.Id == req.Id, ct);
                if (a == null) return NotFound($"Alert {req.Id} not found.");

                if (!string.Equals(a.State, AlertStates.New, StringComparison.OrdinalIgnoreCase))
                    return BadRequest($"Alert {req.Id} is not in 'New' (state={a.State}).");

                var dir = (a.Direction ?? "Long").Trim().ToLowerInvariant();
                bool isLong = dir == "long" || dir == "buy";
                bool isShort = dir == "short" || dir == "sell";

                bool eligible =
                    isLong ? (req.Ask >= a.AlertPrice) :
                    isShort ? (req.Bid <= a.AlertPrice) :
                    (req.Ask >= a.AlertPrice);

                if (!eligible)
                {
                    return Ok(new
                    {
                        promoted = false,
                        reason = "price-condition-not-met",
                        a.Id,
                        a.Symbol,
                        a.Direction,
                        a.AlertPrice,
                        req.Bid,
                        req.Ask
                    });
                }

                a.State = AlertStates.Tracking;
                a.UpdatedAt = DateTime.UtcNow;
                await _db.SaveChangesAsync(ct);

                _log?.LogInformation(
                    "Promotion new->tracking id={Id} sym={Sym} dir={Dir} ap={AP} bid={Bid} ask={Ask} at={AtUtc}",
                    a.Id, a.Symbol, a.Direction, a.AlertPrice, req.Bid, req.Ask, DateTime.UtcNow);

                return Ok(new
                {
                    promoted = true,
                    newState = a.State,
                    a.Id,
                    a.Symbol,
                    a.Direction,
                    a.AlertPrice,
                    req.Bid,
                    req.Ask
                });
            }
            catch (Exception ex)
            {
                _log?.LogError(ex, "new-to-tracking failed id={Id}", req?.Id);
                return BadRequest(new { title = "Unhandled", message = ex.Message });
            }
        }

        /// <summary>
        /// TRACKING -> ACTIVE (price gate)
        /// Long:  Ask >= AlertPrice
        /// Short: Bid <= AlertPrice
        /// Body: { "id": 2, "bid": 0.90150, "ask": 0.90190 }
        /// </summary>
        [HttpPost("promote/tracking-to-active")]
        public async Task<IActionResult> PromoteTrackingToActive([FromBody] PromoteRequest req, CancellationToken ct)
        {
            try
            {
                if (req is null || req.Id <= 0) return BadRequest("Missing id.");

                var a = await _db.Alerts.FirstOrDefaultAsync(x => x.Id == req.Id, ct);
                if (a == null) return NotFound($"Alert {req.Id} not found.");

                if (!string.Equals(a.State, AlertStates.Tracking, StringComparison.OrdinalIgnoreCase))
                    return BadRequest($"Alert {req.Id} is not in 'Tracking' (state={a.State}).");

                var dir = (a.Direction ?? "Long").Trim().ToLowerInvariant();
                bool isLong = dir == "long" || dir == "buy";
                bool isShort = dir == "short" || dir == "sell";

                bool eligible =
                    isLong ? (req.Ask >= a.AlertPrice) :
                    isShort ? (req.Bid <= a.AlertPrice) :
                    (req.Ask >= a.AlertPrice);

                if (!eligible)
                {
                    return Ok(new
                    {
                        promoted = false,
                        reason = "price-condition-not-met",
                        a.Id,
                        a.Symbol,
                        a.Direction,
                        a.AlertPrice,
                        req.Bid,
                        req.Ask
                    });
                }

                a.State = AlertStates.Active;
                a.UpdatedAt = DateTime.UtcNow;
                await _db.SaveChangesAsync(ct);

                _log?.LogInformation(
                    "Promotion tracking->active id={Id} sym={Sym} dir={Dir} ap={AP} bid={Bid} ask={Ask} at={AtUtc}",
                    a.Id, a.Symbol, a.Direction, a.AlertPrice, req.Bid, req.Ask, DateTime.UtcNow);

                return Ok(new
                {
                    promoted = true,
                    newState = a.State,
                    a.Id,
                    a.Symbol,
                    a.Direction,
                    a.AlertPrice,
                    req.Bid,
                    req.Ask
                });
            }
            catch (Exception ex)
            {
                _log?.LogError(ex, "tracking-to-active failed id={Id}", req?.Id);
                return BadRequest(new { title = "Unhandled", message = ex.Message });
            }
        }

        // ==================== EXIT / CLOSE ====================

        [HttpPost("exit")]
        public async Task<IActionResult> RecordExit([FromBody] ExitRequest req, CancellationToken ct)
        {
            if (req is null || req.Id <= 0) return BadRequest("Missing id.");

            var a = await _db.Alerts.FirstOrDefaultAsync(x => x.Id == req.Id, ct);
            if (a == null) return NotFound($"Alert {req.Id} not found.");

            if (!string.Equals(a.State, AlertStates.Active, StringComparison.OrdinalIgnoreCase))
                return BadRequest($"Alert {req.Id} is not in 'Active' (state={a.State}).");

            a.ExitPrice = req.ExitPrice;
            a.ExitReason = string.IsNullOrWhiteSpace(req.Reason) ? null : req.Reason.Trim();
            a.ExitedAt = DateTime.UtcNow;
            a.UpdatedAt = DateTime.UtcNow;

            await _db.SaveChangesAsync(ct);

            _log?.LogInformation("Exit active id={Id} sym={Sym} dir={Dir} exitPrice={Exit} reason={Reason} at={AtUtc}",
                a.Id, a.Symbol, a.Direction, a.ExitPrice, a.ExitReason ?? "(none)", DateTime.UtcNow);

            return Ok(new
            {
                saved = true,
                a.Id,
                a.Symbol,
                a.Direction,
                a.State,
                a.ExitPrice,
                a.ExitReason,
                a.ExitedAt
            });
        }

        // NOTE: we intentionally DO NOT have a stray [HttpPost("close")] route.
        // The actual closing endpoint is "close-active" below.

        [HttpPost("close-active")]
        public async Task<IActionResult> Close([FromBody] CloseRequest req, CancellationToken ct)
        {
            if (req is null || req.Id <= 0) return BadRequest("Missing id.");

            var a = await _db.Alerts.FirstOrDefaultAsync(x => x.Id == req.Id, ct);
            if (a == null) return NotFound($"Alert {req.Id} not found.");

            if (!string.Equals(a.State, AlertStates.Active, StringComparison.OrdinalIgnoreCase))
                return BadRequest($"Alert {req.Id} is not in 'Active' (state={a.State}).");

            if (a.ExitedAt == null || a.ExitPrice == null)
                return BadRequest($"Alert {req.Id} has no recorded exit yet.");

            a.State = StateExited; // model stores this as string
            a.UpdatedAt = DateTime.UtcNow;

            await _db.SaveChangesAsync(ct);

            _log?.LogInformation("Close active->exited id={Id} sym={Sym} exitPrice={Exit} at={AtUtc}",
                a.Id, a.Symbol, a.ExitPrice, DateTime.UtcNow);

            return Ok(new
            {
                closed = true,
                a.Id,
                a.Symbol,
                a.State,
                a.ExitPrice,
                a.ExitReason,
                a.ExitedAt
            });
        }

        // ==================== TEST SEED ====================

        public sealed class SeedNewRequest
        {
            public string? Symbol { get; set; } = "TEST_USD";
            public string? Direction { get; set; } = "Long"; // "Long" | "Short"
            public decimal AlertPrice { get; set; } = 1.00000m;
        }

        // POST: /api/lifecycle/admin/test/seed-new
        [HttpPost("test/seed-new")]
        public async Task<IActionResult> SeedNew([FromBody] SeedNewRequest req, CancellationToken ct)
        {
            if (req == null) return BadRequest("Body required.");

            // start with requested symbol (or default)
            var baseSym = string.IsNullOrWhiteSpace(req.Symbol) ? "TEST_USD" : req.Symbol.Trim();

            // ensure uniqueness under unique index on Alerts.Symbol
            string sym = baseSym;
            int i = 0;
            while (await _db.Alerts.AsNoTracking().AnyAsync(x => x.Symbol == sym, ct))
            {
                i++;
                sym = $"{baseSym}_{i:D3}";
            }

            var a = new Alert
            {
                Symbol = sym,
                Direction = string.IsNullOrWhiteSpace(req.Direction) ? "Long" : req.Direction!.Trim(),
                AlertPrice = req.AlertPrice <= 0 ? 1.00000m : req.AlertPrice,
                State = AlertStates.New,
                CreatedAt = DateTime.UtcNow,
                UpdatedAt = DateTime.UtcNow
            };

            _db.Alerts.Add(a);
            await _db.SaveChangesAsync(ct);

            _log?.LogInformation("SeedNew id={Id} sym={Sym} dir={Dir} ap={AP} at={AtUtc}",
                a.Id, a.Symbol, a.Direction, a.AlertPrice, DateTime.UtcNow);

            return Ok(new
            {
                saved = true,
                a.Id,
                a.Symbol,
                a.Direction,
                a.AlertPrice,
                a.State,
                a.CreatedAt
            });
        }

        // ==================== READ-ONLY HELPERS ====================

        // GET: /api/lifecycle/admin/exited
        [HttpGet("exited")]
        public async Task<IActionResult> GetExited([FromQuery] int take = 50, CancellationToken ct = default)
        {
            take = ClampTake(take);

            var items = await _db.Alerts
                .AsNoTracking()
                .Where(a => a.State == StateExited)
                .OrderByDescending(a => a.ExitedAt ?? a.UpdatedAt ?? a.CreatedAt)
                .Take(take)
                .Select(a => new
                {
                    a.Id,
                    a.Symbol,
                    a.Direction,
                    a.State,
                    a.ExitPrice,
                    a.ExitReason,
                    a.ExitedAt,
                    a.UpdatedAt
                })
                .ToListAsync(ct);

            return Ok(new { count = items.Count, items });
        }

        // GET: /api/lifecycle/admin/probe
        [HttpGet("probe")]
        public async Task<IActionResult> Probe([FromQuery] int take = 50, CancellationToken ct = default)
        {
            take = ClampTake(take);

            var items = await _db.Alerts
                .AsNoTracking()
                .OrderByDescending(a => a.UpdatedAt ?? a.CreatedAt)
                .Take(take)
                .Select(a => new
                {
                    a.Id,
                    a.Symbol,
                    a.Direction,
                    a.State,
                    a.AlertPrice,
                    a.UpdatedAt
                })
                .ToListAsync(ct);

            return Ok(new { count = items.Count, items });
        }

        // GET: /api/lifecycle/admin/recent
        [HttpGet("recent")]
        public async Task<IActionResult> GetRecent([FromQuery] int take = 50, CancellationToken ct = default)
        {
            take = ClampTake(take);

            var items = await _db.Alerts
                .AsNoTracking()
                .OrderByDescending(x => x.UpdatedAt)
                .Take(take)
                .Select(a => new
                {
                    a.Id,
                    a.Symbol,
                    a.Direction,
                    a.AlertPrice,
                    a.State,
                    a.CreatedAt,
                    a.UpdatedAt,
                    a.ExitPrice,
                    a.ExitReason,
                    a.ExitedAt
                })
                .ToListAsync(ct);

            return Ok(new { count = items.Count, items });
        }

        // GET: /api/lifecycle/admin/debug/price-gate/{id}
        // Returns the price side/op for the next gate (informational helper for PS tests)
        [HttpGet("debug/price-gate/{id:int}")]
        public async Task<IActionResult> GetPriceGate(int id, CancellationToken ct)
        {
            var a = await _db.Alerts.AsNoTracking().FirstOrDefaultAsync(x => x.Id == id, ct);
            if (a == null) return NotFound();

            var dir = (a.Direction ?? "Long").Trim().ToLowerInvariant();
            bool isLong = dir == "long" || dir == "buy";
            bool isShort = dir == "short" || dir == "sell";

            string phase, side, op;
            if (string.Equals(a.State, AlertStates.New, StringComparison.OrdinalIgnoreCase))
            {
                phase = "N2T";
                side = isShort ? "Bid" : "Ask";
                op = isShort ? "<=" : ">=";
            }
            else if (string.Equals(a.State, AlertStates.Tracking, StringComparison.OrdinalIgnoreCase))
            {
                phase = "T2A";
                side = isShort ? "Bid" : "Ask";
                op = isShort ? "<=" : ">=";
            }
            else
            {
                phase = "None";
                side = "Ask";
                op = ">=";
            }

            return Ok(new
            {
                id = a.Id,
                phase,
                side,
                op,
                threshold = a.AlertPrice
            });
        }

        // ==================== DTOs ====================

        public class PromoteRequest
        {
            public int Id { get; set; }
            public decimal Bid { get; set; }
            public decimal Ask { get; set; }
        }

        public class ExitRequest
        {
            public int Id { get; set; }
            public decimal ExitPrice { get; set; }
            public string? Reason { get; set; }
        }

        public class CloseRequest
        {
            public int Id { get; set; }
        }
    }
}
