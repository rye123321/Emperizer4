using System.Globalization;
using Microsoft.AspNetCore.Mvc;
using Emperizer.Data;
using Emperizer.Data.Models; // AlertStates

namespace Emperizer.Web.Controllers;

[ApiController]
[Route("api/alerts")]
public class AlertsController : ControllerBase
{
    private readonly EmperizerDbContext _db;
    public AlertsController(EmperizerDbContext db) => _db = db;

    // GET /api/alerts  -> same as /api/alerts/recent (for compatibility)
    [HttpGet]
    public IActionResult GetAll([FromQuery] int? page = null, [FromQuery] int? pageSize = null, [FromQuery] string? sort = null,
                                [FromQuery] string? state = null, [FromQuery] string? symbol = null, [FromQuery] string? direction = null, [FromQuery] DateTime? since = null)
        => Recent(page, pageSize, sort, state, symbol, direction, since);

    // ---------- get by id ----------
    // GET /api/alerts/6
    [HttpGet("{id:int}")]
    public IActionResult GetOne(int id)
    {
        var a = _db.Alerts.FirstOrDefault(x => x.Id == id);
        if (a is null) return NotFound(new { ok = false, id, error = "not-found" });
        return Ok(new
        {
            ok = true,
            a.Id,
            a.Symbol,
            a.Direction,
            a.State,
            a.AlertPrice,
            a.TargetPrice,
            a.PhantomStop,
            a.CreatedAt,
            a.UpdatedAt,   // ← added
            a.ExitPrice,
            a.ExitReason,
            a.ExitedAt
        });

    }

    // GET /api/alerts/ping
    [HttpGet("ping")]
    public IActionResult Ping() => Ok(new { ok = true, at = DateTime.UtcNow });

    public record AlertCreateDto(string Symbol, string Direction, string AlertPrice, string TargetPrice, string PhantomStop);

    [HttpPost]
    public IActionResult Upsert(AlertCreateDto dto)
    {
        if (string.IsNullOrWhiteSpace(dto.Symbol))
            return BadRequest("Symbol is required.");

        var sym = dto.Symbol.Trim().ToUpperInvariant();

        // Normalize direction
        var dir = (dto.Direction ?? "").Trim();
        dir = dir.Equals("Long", StringComparison.OrdinalIgnoreCase) ? "Buy" :
              dir.Equals("Short", StringComparison.OrdinalIgnoreCase) ? "Sell" : dir;

        if (!dir.Equals("Buy", StringComparison.OrdinalIgnoreCase) &&
            !dir.Equals("Sell", StringComparison.OrdinalIgnoreCase))
            return BadRequest("Direction must be 'Long'/'Short' or 'Buy'/'Sell'.");

        // Parse numbers with invariant culture
        if (!decimal.TryParse(dto.AlertPrice, NumberStyles.Any, CultureInfo.InvariantCulture, out var alert) ||
            !decimal.TryParse(dto.TargetPrice, NumberStyles.Any, CultureInfo.InvariantCulture, out var target) ||
            !decimal.TryParse(dto.PhantomStop, NumberStyles.Any, CultureInfo.InvariantCulture, out var phantom))
        {
            return BadRequest("Prices must be numbers (use '.' as the decimal separator).");
        }

        var existing = _db.Alerts.SingleOrDefault(a => a.Symbol == sym);

        if (existing is null)
        {
            var a = new Alert
            {
                Symbol = sym,
                Direction = dir,
                AlertPrice = alert,
                TargetPrice = target,
                PhantomStop = phantom,
                State = AlertStates.New,
                CreatedAt = DateTime.UtcNow
            };
            _db.Alerts.Add(a);
            _db.SaveChanges();
            return Ok(new { id = a.Id, updated = false });
        }
        else
        {
            existing.Direction = dir;
            existing.AlertPrice = alert;
            existing.TargetPrice = target;
            existing.PhantomStop = phantom;

            // ✅ never touch CreatedAt on updates; stamp UpdatedAt instead
            existing.UpdatedAt = DateTime.UtcNow;

            _db.SaveChanges();
            return Ok(new { id = existing.Id, updated = true });

        }
    }

    // GET /api/alerts/recent
    // Optional:
    //   paging: ?page=1&pageSize=50
    //   sorting: &sort=symbol | -symbol | created | -created
    //   filters: &state=New|Tracking|Active|Exited
    //            &symbol=AUD   (prefix or exact, case-insensitive)
    //            &direction=Buy|Sell
    //            &since=2025-10-15T00:00:00Z
    // If ALL params are omitted, behavior is unchanged (full list, previous default ordering).
    [HttpGet("recent")]
    public IActionResult Recent(
        [FromQuery] int? page = null,
        [FromQuery] int? pageSize = null,
        [FromQuery] string? sort = null,
        [FromQuery] string? state = null,
        [FromQuery] string? symbol = null,
        [FromQuery] string? direction = null,
        [FromQuery] DateTime? since = null)
    {
        var q = _db.Alerts.AsQueryable();

        // filters (all optional)
        if (!string.IsNullOrWhiteSpace(state))
        {
            var s = state.Trim();
            q = q.Where(a => a.State == s);
        }

        if (!string.IsNullOrWhiteSpace(symbol))
        {
            var s = symbol.Trim().ToUpperInvariant();
            q = q.Where(a => a.Symbol.ToUpper() == s || a.Symbol.ToUpper().StartsWith(s));
        }

        if (!string.IsNullOrWhiteSpace(direction))
        {
            var d = direction.Trim();
            q = q.Where(a => a.Direction == d);
        }

        if (since.HasValue)
        {
            q = q.Where(a => a.CreatedAt >= since.Value);
        }

        // sorting
        var srt = (sort ?? "").Trim().ToLowerInvariant();
        q = srt switch
        {
            "symbol" => q.OrderBy(a => a.Symbol).ThenBy(a => a.Id),
            "-symbol" => q.OrderByDescending(a => a.Symbol).ThenByDescending(a => a.Id),
            "created" => q.OrderBy(a => a.CreatedAt).ThenBy(a => a.Id),
            "-created" => q.OrderByDescending(a => a.CreatedAt).ThenByDescending(a => a.Id),
            _ => q.OrderBy(a => a.Symbol).ThenBy(a => a.Id) // previous default visible ordering
        };

        // projection (same shape as before)
        var shaped = q.Select(a => new {
            id = a.Id,
            symbol = a.Symbol,
            direction = a.Direction,
            state = a.State,
            alertPrice = a.AlertPrice,
            targetPrice = a.TargetPrice,
            phantomStop = a.PhantomStop,
            createdAt = a.CreatedAt,
            updatedAt = a.UpdatedAt   // ← added
        });

        // If caller provided no paging/sort/filter params at all, return full list (old behavior)
        bool anyParam =
            page.HasValue || pageSize.HasValue || !string.IsNullOrWhiteSpace(sort) ||
            !string.IsNullOrWhiteSpace(state) || !string.IsNullOrWhiteSpace(symbol) ||
            !string.IsNullOrWhiteSpace(direction) || since.HasValue;

        if (!anyParam)
        {
            return Ok(shaped.ToList());
        }

        // paging if requested
        int p = Math.Max(1, page ?? 1);
        int ps = Math.Clamp(pageSize ?? 50, 1, 500);

        var total = shaped.Count();
        var items = shaped.Skip((p - 1) * ps).Take(ps).ToList();

        return Ok(new
        {
            ok = true,
            total,
            page = p,
            pageSize = ps,
            sort = string.IsNullOrWhiteSpace(sort) ? "(default)" : sort,
            state = state ?? "(any)",
            symbol = symbol ?? "(any)",
            direction = direction ?? "(any)",
            since = since?.ToString("o") ?? "(none)",
            items
        });
    }
}

