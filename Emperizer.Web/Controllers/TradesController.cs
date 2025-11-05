using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Emperizer.Data;

namespace Emperizer.Web.Controllers
{
    [ApiController]
    [Route("api/[controller]")]
    public class TradesController : ControllerBase
    {
        private readonly EmperizerDbContext _db;
        public TradesController(EmperizerDbContext db) => _db = db;

        /// <summary>
        /// Read-only paged summary of recent trade-like events derived from Alerts.
        /// GET /api/trades/summary?symbol=AUD_CAD&page=1&pageSize=25
        /// Back-compat: limit=50 still works (equivalent to page=1&pageSize=limit).
        /// </summary>
        [HttpGet("summary")]
        public async Task<IActionResult> GetSummary(
            [FromQuery] string? symbol = null,
            [FromQuery] int? page = null,
            [FromQuery] int? pageSize = null,
            [FromQuery] int? limit = null,
            CancellationToken ct = default)
        {
            // Determine effective paging
            int effPage;
            int effSize;

            if (page.HasValue || pageSize.HasValue)
            {
                effPage = Math.Max(1, page ?? 1);
                effSize = pageSize ?? limit ?? 50;
            }
            else
            {
                // Legacy behavior: page 1 of 'limit' rows (default 50)
                effPage = 1;
                effSize = limit ?? 50;
            }

            // Clamp page size
            if (effSize <= 0) effSize = 50;
            if (effSize > 500) effSize = 500;

            var q = _db.Alerts.AsNoTracking();

            // Case-insensitive symbol filter (consistent with prior controller)
            if (!string.IsNullOrWhiteSpace(symbol))
            {
                var sym = symbol.Trim().ToUpperInvariant();
                q = q.Where(a => a.Symbol.ToUpper() == sym);
            }

            // Total BEFORE paging
            var total = await q.LongCountAsync(ct);

            // Page slice (deterministic order: newest first, then id)
            var items = await q
                .OrderByDescending(a => a.CreatedAt)
                .ThenByDescending(a => a.Id)
                .Skip((effPage - 1) * effSize)
                .Take(effSize)
                .Select(a => new
                {
                    symbol = a.Symbol,
                    side = a.Direction,      // "Buy" / "Sell"
                    ts = a.CreatedAt,        // event time
                    price = a.AlertPrice,    // source price from alert
                    state = a.State,         // "New" / "Tracking" / "Active" / "Exited"
                    exitPrice = a.ExitPrice, // nullable
                    exitReason = a.ExitReason,
                    exitedAt = a.ExitedAt
                })
                .ToListAsync(ct);

            // Keep "count" for current UI; add total/page/pageSize for new paging UI
            return Ok(new
            {
                ok = true,
                total,
                page = effPage,
                pageSize = effSize,
                count = total,
                items
            });
        }
    }
}
