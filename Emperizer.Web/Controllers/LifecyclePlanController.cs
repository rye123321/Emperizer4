using System;
using System.Linq;
using System.Threading.Tasks;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Emperizer.Data;          // DbContext namespace
using Emperizer.Data.Models;   // If your Alert model lives here; if not, remove this line

namespace Emperizer.Web.Controllers
{
    [ApiController]
    [Route("api/lifecycle")]
    public class LifecyclePlanController : ControllerBase
    {
        private readonly EmperizerDbContext _db;

        public LifecyclePlanController(EmperizerDbContext db)
        {
            _db = db;
        }

        /// <summary>
        /// Returns the single next best action for the operator.
        /// Priority: Active (manage exits) > Tracking (wait for trigger) > New (promote to Tracking).
        /// Optional ?symbol= filter; if omitted we pick the earliest/most recent per state.
        /// </summary>
        /// GET /api/lifecycle/next
        /// GET /api/lifecycle/next?symbol=GBP_HKD
        [HttpGet("next")]
        public async Task<IActionResult> GetNext([FromQuery] string? symbol = null)
        {
            // Pull fast aggregates first (cheap with the index you just added)
            var total = await _db.Alerts.CountAsync();
            var exited = await _db.Alerts.Where(a => a.State == "Exited").CountAsync();
            var trackingCount = await _db.Alerts.Where(a => a.State == "Tracking").CountAsync();
            var activeCount = await _db.Alerts.Where(a => a.State == "Active").CountAsync();
            var newCount = await _db.Alerts.Where(a => a.State == "New").CountAsync();

            // Helper to apply optional symbol filter
            IQueryable<Alert> Filter(IQueryable<Alert> q) =>
                string.IsNullOrWhiteSpace(symbol) ? q : q.Where(a => a.Symbol == symbol);

            // 1) If any Active – highest priority (manage exits)
            var active = await Filter(_db.Alerts.Where(a => a.State == "Active"))
                .OrderBy(a => a.CreatedAt)
                .FirstOrDefaultAsync();

            if (active != null)
            {
                var msg = DescribeActive(active);
                return Ok(new NextActionDto("Active", active.Id, active.Symbol, msg, active.Direction,
                    active.AlertPrice, active.TargetPrice, active.PhantomStop, active.CreatedAt,
                    total, exited, trackingCount, activeCount, newCount));
            }

            // 2) If any Tracking – second priority (waiting to fill)
            var tracking = await Filter(_db.Alerts.Where(a => a.State == "Tracking"))
                .OrderByDescending(a => a.CreatedAt)
                .FirstOrDefaultAsync();

            if (tracking != null)
            {
                var msg = DescribeTracking(tracking);
                return Ok(new NextActionDto("Tracking", tracking.Id, tracking.Symbol, msg, tracking.Direction,
                    tracking.AlertPrice, tracking.TargetPrice, tracking.PhantomStop, tracking.CreatedAt,
                    total, exited, trackingCount, activeCount, newCount));
            }

            // 3) Otherwise, propose the freshest New alert to start tracking
            var fresh = await Filter(_db.Alerts.Where(a => a.State == "New"))
                .OrderByDescending(a => a.CreatedAt)
                .FirstOrDefaultAsync();

            if (fresh != null)
            {
                var msg = DescribeNew(fresh);
                return Ok(new NextActionDto("New", fresh.Id, fresh.Symbol, msg, fresh.Direction,
                    fresh.AlertPrice, fresh.TargetPrice, fresh.PhantomStop, fresh.CreatedAt,
                    total, exited, trackingCount, activeCount, newCount));
            }

            // Nothing to do
            return Ok(new
            {
                message = "No pending actions.",
                totals = new { total, exited, trackingCount, activeCount, newCount }
            });
        }

        private static string DescribeActive(Alert a)
        {
            // Managing an already-entered position: watch TP/SL or exit plan.
            // Direction-specific phrasing:
            var tp = a.TargetPrice;
            var sl = a.PhantomStop;
            var d = a.Direction?.Trim().ToLowerInvariant();

            var levels = d == "buy"
                ? $"TP >= {tp}, SL <= {sl}"
                : $"TP <= {tp}, SL >= {sl}";

            return $"Manage ACTIVE #{a.Id} {a.Symbol} ({a.Direction}). Monitor exits: {levels}.";
        }

        private static string DescribeTracking(Alert a)
        {
            var d = a.Direction?.Trim().ToLowerInvariant();
            // While tracking, we want an entry trigger around the alert price
            // Use Bid for Sell, Ask for Buy (matches your planner log style)
            var trigger = d == "buy"
                ? $"needs Ask >= {a.AlertPrice}"
                : $"needs Bid <= {a.AlertPrice}";

            return $"TRACKING candidate #{a.Id} {a.Symbol} {a.Direction} → {trigger} (TP {a.TargetPrice}, SL {a.PhantomStop}).";
        }

        private static string DescribeNew(Alert a)
        {
            var d = a.Direction?.Trim().ToLowerInvariant();
            var trigger = d == "buy"
                ? $"start tracking when Ask approaches {a.AlertPrice}"
                : $"start tracking when Bid approaches {a.AlertPrice}";

            return $"NEW candidate #{a.Id} {a.Symbol} {a.Direction}. Suggest: {trigger} (TP {a.TargetPrice}, SL {a.PhantomStop}).";
        }

        public record NextActionDto(
            string state,
            int id,
            string symbol,
            string instruction,
            string direction,
            decimal alertPrice,
            decimal targetPrice,
            decimal phantomStop,
            DateTime createdAt,
            int total,
            int exitedCount,
            int trackingCount,
            int activeCount,
            int newCount
        );
    }
}
