using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Emperizer.Data;

namespace Emperizer.Web.Controllers
{
    [ApiController]
    [Route("api/[controller]")]
    public class InstrumentsController : ControllerBase
    {
        private readonly EmperizerDbContext _db;

        public InstrumentsController(EmperizerDbContext db) => _db = db;

        // ------------------------------------------------------------------
        // (kept) GET /api/instruments  -> your static list, unchanged
        // ------------------------------------------------------------------
        [HttpGet]
        public IActionResult Get()
        {
            var list = StaticInstruments.All;
            return Ok(list);
        }

        // ------------------------------------------------------------------
        // (fixed) GET /api/instruments/rollup?page=1&pageSize=50&q=AUD
        // Two-phase approach avoids EF GroupBy translation issues:
        //   1) page distinct symbols
        //   2) compute counts + latest rows only for those symbols
        // ------------------------------------------------------------------
        [HttpGet("rollup")]
        public async Task<IActionResult> GetRollup(
            [FromQuery] int page = 1,
            [FromQuery] int pageSize = 50,
            [FromQuery] string? q = null,
            CancellationToken ct = default)
        {
            page = Math.Max(1, page);
            pageSize = Math.Clamp(pageSize, 1, 200);

            var baseQ = _db.Alerts.AsNoTracking();

            if (!string.IsNullOrWhiteSpace(q))
            {
                var qnorm = q.Trim().ToUpperInvariant();
                baseQ = baseQ.Where(a => a.Symbol.ToUpper().StartsWith(qnorm));
            }

            // ---- Phase 1: page distinct symbols (simple, stable translation) ----
            var total = await baseQ
                .Select(a => a.Symbol)
                .Distinct()
                .CountAsync(ct);

            var pageSymbols = await baseQ
                .Select(a => a.Symbol)
                .Distinct()
                .OrderBy(s => s)
                .Skip((page - 1) * pageSize)
                .Take(pageSize)
                .ToListAsync(ct);

            if (pageSymbols.Count == 0)
            {
                return Ok(new
                {
                    ok = true,
                    total,
                    page,
                    pageSize,
                    q = string.IsNullOrWhiteSpace(q) ? "(none)" : q,
                    items = Array.Empty<object>()
                });
            }

            // ---- Phase 2a: counts by state for the page symbols ----
            var countsRaw = await _db.Alerts.AsNoTracking()
                .Where(a => pageSymbols.Contains(a.Symbol))
                .GroupBy(a => new { a.Symbol, a.State })
                .Select(g => new { g.Key.Symbol, g.Key.State, Count = g.Count() })
                .ToListAsync(ct);

            var countBySymbol = new Dictionary<string, (int total, int @new, int tracking, int active, int exited)>(StringComparer.OrdinalIgnoreCase);
            foreach (var sym in pageSymbols) countBySymbol[sym] = (0, 0, 0, 0, 0);

            foreach (var row in countsRaw)
            {
                var val = countBySymbol[row.Symbol];
                val.total += row.Count;
                switch (row.State)
                {
                    case "New": val.@new += row.Count; break;
                    case "Tracking": val.tracking += row.Count; break;
                    case "Active": val.active += row.Count; break;
                    case "Exited": val.exited += row.Count; break;
                }
                countBySymbol[row.Symbol] = val;
            }

            // ---- Phase 2b: latest alert per symbol ----
            var latestKeys = await _db.Alerts.AsNoTracking()
                .Where(a => pageSymbols.Contains(a.Symbol))
                .GroupBy(a => a.Symbol)
                .Select(g => g
                    .OrderByDescending(a => a.CreatedAt)
                    .ThenByDescending(a => a.Id)
                    .Select(a => new { a.Symbol, a.Id })
                    .First())
                .ToListAsync(ct);

            var latestIds = latestKeys.Select(k => k.Id).ToList();

            var latestRows = await _db.Alerts.AsNoTracking()
                .Where(a => latestIds.Contains(a.Id))
                .Select(a => new
                {
                    a.Symbol,
                    a.Direction,
                    a.State,
                    a.AlertPrice,
                    a.TargetPrice,
                    a.PhantomStop,
                    a.CreatedAt
                })
                .ToListAsync(ct);

            var latestLookup = latestRows.ToDictionary(r => r.Symbol, r => r, StringComparer.OrdinalIgnoreCase);

            // Keep symbol order stable (alphabetical as paged above)
            var items = pageSymbols.Select(sym => new
            {
                symbol = sym,
                counts = new
                {
                    total = countBySymbol[sym].total,
                    @new = countBySymbol[sym].@new,
                    tracking = countBySymbol[sym].tracking,
                    active = countBySymbol[sym].active,
                    exited = countBySymbol[sym].exited
                },
                latest = latestLookup.TryGetValue(sym, out var r) ? r : null
            });

            return Ok(new
            {
                ok = true,
                total,
                page,
                pageSize,
                q = string.IsNullOrWhiteSpace(q) ? "(none)" : q,
                items
            });
        }

        // ------------------------------------------------------------------
        // (kept) GET /api/instruments/{symbol}/latest
        // ------------------------------------------------------------------
        [HttpGet("{symbol}/latest")]
        public async Task<IActionResult> GetLatestForSymbol(string symbol, CancellationToken ct = default)
        {
            if (string.IsNullOrWhiteSpace(symbol))
                return BadRequest("symbol required.");

            var sym = symbol.Trim().ToUpperInvariant();

            var row = await _db.Alerts.AsNoTracking()
                .Where(a => a.Symbol.ToUpper() == sym)
                .OrderByDescending(a => a.CreatedAt)
                .ThenByDescending(a => a.Id)
                .Select(a => new
                {
                    a.Id,
                    a.Symbol,
                    a.Direction,
                    a.State,
                    a.AlertPrice,
                    a.TargetPrice,
                    a.PhantomStop,
                    a.CreatedAt,
                    a.ExitPrice,
                    a.ExitReason,
                    a.ExitedAt
                })
                .FirstOrDefaultAsync(ct);

            if (row is null) return NotFound(new { ok = false, symbol = sym, error = "no-alerts" });
            return Ok(new { ok = true, item = row });
        }
    }

    // ----------------------------------------------------------------------
    // Your original static list (unchanged)
    // ----------------------------------------------------------------------
    internal static class StaticInstruments
    {
        public static readonly object[] All = new object[]
        {
            new { symbol="AUD_CAD", name="AUD/CAD" },
            new { symbol="AUD_CHF", name="AUD/CHF" },
            new { symbol="AUD_HKD", name="AUD/HKD" },
            new { symbol="AUD_JPY", name="AUD/JPY" },
            new { symbol="AUD_NZD", name="AUD/NZD" },
            new { symbol="AUD_SGD", name="AUD/SGD" },
            new { symbol="AUD_USD", name="AUD/USD" },
            new { symbol="CAD_CHF", name="CAD/CHF" },
            new { symbol="CAD_HKD", name="CAD/HKD" },
            new { symbol="CAD_JPY", name="CAD/JPY" },
            new { symbol="CAD_SGD", name="CAD/SGD" },
            new { symbol="CHF_HKD", name="CHF/HKD" },
            new { symbol="CHF_JPY", name="CHF/JPY" },
            new { symbol="CHF_ZAR", name="CHF/ZAR" },
            new { symbol="EUR_AUD", name="EUR/AUD" },
            new { symbol="EUR_CAD", name="EUR/CAD" },
            new { symbol="EUR_CHF", name="EUR/CHF" },
            new { symbol="EUR_CZK", name="EUR/CZK" },
            new { symbol="EUR_DKK", name="EUR/DKK" },
            new { symbol="EUR_GBP", name="EUR/GBP" },
            new { symbol="EUR_HKD", name="EUR/HKD" },
            new { symbol="EUR_HUF", name="EUR/HUF" },
            new { symbol="EUR_JPY", name="EUR/JPY" },
            new { symbol="EUR_NOK", name="EUR/NOK" },
            new { symbol="EUR_NZD", name="EUR/NZD" },
            new { symbol="EUR_PLN", name="EUR/PLN" },
            new { symbol="EUR_SEK", name="EUR/SEK" },
            new { symbol="EUR_SGD", name="EUR/SGD" },
            new { symbol="EUR_TRY", name="EUR/TRY" },
            new { symbol="EUR_USD", name="EUR/USD" },
            new { symbol="GBP_AUD", name="GBP/AUD" },
            new { symbol="GBP_CAD", name="GBP/CAD" },
            new { symbol="GBP_CHF", name="GBP/CHF" },
            new { symbol="GBP_HKD", name="GBP/HKD" },
            new { symbol="GBP_JPY", name="GBP/JPY" },
            new { symbol="GBP_NZD", name="GBP/NZD" },
            new { symbol="GBP_PLN", name="GBP/PLN" },
            new { symbol="GBP_USD", name="GBP/USD" },
            new { symbol="HKD_JPY", name="HKD/JPY" },
            new { symbol="NZD_CAD", name="NZD/CAD" },
            new { symbol="NZD_CHF", name="NZD/CHF" },
            new { symbol="NZD_JPY", name="NZD/JPY" },
            new { symbol="NZD_SGD", name="NZD/SGD" },
            new { symbol="NZD_USD", name="NZD/USD" },
            new { symbol="SGD_CHF", name="SGD/CHF" },
            new { symbol="SGD_JPY", name="SGD/JPY" },
            new { symbol="USD_CAD", name="USD/CAD" },
            new { symbol="USD_CHF", name="USD/CHF" },
            new { symbol="USD_CNH", name="USD/CNH" },
            new { symbol="USD_CZK", name="USD/CZK" },
            new { symbol="USD_DKK", name="USD/DKK" },
            new { symbol="USD_HKD", name="USD/HKD" },
            new { symbol="USD_HUF", name="USD/HUF" },
            new { symbol="USD_INR", name="USD/INR" },
            new { symbol="USD_JPY", name="USD/JPY" },
            new { symbol="USD_MXN", name="USD/MXN" },
            new { symbol="USD_NOK", name="USD/NOK" },
            new { symbol="USD_PLN", name="USD/PLN" },
            new { symbol="USD_SEK", name="USD/SEK" },
            new { symbol="USD_SGD", name="USD/SGD" },
            new { symbol="USD_TRY", name="USD/TRY" },
            new { symbol="USD_ZAR", name="USD/ZAR" },
        };
    }
}
