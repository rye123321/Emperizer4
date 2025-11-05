// File: Emperizer.Web/Controllers/DailyStatsController.cs
using System;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Emperizer.Data;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace Emperizer.Web.Controllers
{
    [ApiController]
    [Route("api/lifecycle/stats/daily")]
    public sealed class DailyStatsController : ControllerBase
    {
        private readonly EmperizerDbContext _db;

        public DailyStatsController(EmperizerDbContext db)
        {
            _db = db;
        }

        public sealed class DailyRow
        {
            public DateTime Date { get; set; }     // UTC date (00:00:00)
            public int Exited { get; set; }
            public int Wins { get; set; }
            public int Losses { get; set; }
            public double WinRate { get; set; }     // 0..1
        }

        // GET /api/lifecycle/stats/daily?days=14
        [HttpGet]
        public async Task<IActionResult> Get([FromQuery] int days = 14, CancellationToken ct = default)
        {
            if (days <= 0) days = 14;
            if (days > 90) days = 90;

            var since = DateTime.UtcNow.Date.AddDays(-days + 1); // include today

            var q = await _db.Alerts
                .AsNoTracking()
                .Where(a => a.State == "Exited" && a.ExitedAt != null && a.ExitedAt >= since)
                .Select(a => new
                {
                    Day = a.ExitedAt!.Value.Date,
                    Outcome = a.Outcome,            // "Target" = win; anything else = not win
                    ExitReason = a.ExitReason       // fallback for old rows without Outcome
                })
                .ToListAsync(ct);

            var grouped = q
                .GroupBy(x => x.Day)
                .OrderBy(g => g.Key)
                .Select(g =>
                {
                    var exited = g.Count();
                    // Prefer Outcome; fallback to ExitReason == "Target" for legacy rows
                    var wins = g.Count(x => (x.Outcome != null && x.Outcome == "Target") ||
                                            (x.Outcome == null && x.ExitReason == "Target"));
                    var losses = exited - wins;
                    var winRate = exited == 0 ? 0.0 : (double)wins / exited;

                    return new DailyRow
                    {
                        Date = g.Key,
                        Exited = exited,
                        Wins = wins,
                        Losses = losses,
                        WinRate = Math.Round(winRate, 4)
                    };
                })
                .ToList();

            // Ensure we return a continuous series for the requested window (fill missing days)
            var outStart = since;
            var outEnd = DateTime.UtcNow.Date;
            var byDay = grouped.ToDictionary(r => r.Date);

            var result = Enumerable.Range(0, (outEnd - outStart).Days + 1)
                .Select(i =>
                {
                    var day = outStart.AddDays(i);
                    if (byDay.TryGetValue(day, out var row)) return row;
                    return new DailyRow { Date = day, Exited = 0, Wins = 0, Losses = 0, WinRate = 0.0 };
                })
                .ToList();

            return Ok(result);
        }
    }
}
