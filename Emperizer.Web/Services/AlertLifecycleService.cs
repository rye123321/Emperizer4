using System;
using System.Collections.Concurrent;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using Microsoft.Extensions.DependencyInjection;
using Emperizer.Data;
using Emperizer.Data.Models; // <-- AlertStates

namespace Emperizer.Web.Services
{
    public sealed class PlannerOptions
    {
        public int LoopSeconds { get; set; } = 5;
        public int SampleNew { get; set; } = 3;
        public int SampleTracking { get; set; } = 3;
    }

    public sealed class PromotionOptions
    {
        public decimal BufferAbs { get; set; } = 0.00010m;
        public int DwellMs { get; set; } = 500;
    }

    public sealed class AlertLifecycleService : BackgroundService
    {
        private readonly ILogger<AlertLifecycleService> _log;
        private readonly IServiceScopeFactory _scopeFactory; // use scope factory, not DbContext
        private readonly PlannerOptions _planner;
        private readonly PromotionOptions _promo;
        private readonly IConfiguration _config;

        private readonly ConcurrentDictionary<int, DateTimeOffset> _dwellStart = new();

        public AlertLifecycleService(
            ILogger<AlertLifecycleService> log,
            IServiceScopeFactory scopeFactory,
            IOptions<PlannerOptions> plannerOptions,
            IOptions<PromotionOptions> promoOptions,
            IConfiguration config)
        {
            _log = log;
            _scopeFactory = scopeFactory;
            _planner = plannerOptions.Value;
            _promo = promoOptions.Value;
            _config = config;
        }

        protected override async Task ExecuteAsync(CancellationToken stoppingToken)
        {
            _log.LogInformation("AlertLifecycleService started at {ts}", DateTimeOffset.Now);

            while (!stoppingToken.IsCancellationRequested)
            {
                try
                {
                    await ExecuteOnceAsync(stoppingToken);
                }
                catch (Exception ex)
                {
                    _log.LogError(ex, "Planner loop error.");
                }

                try
                {
                    await Task.Delay(TimeSpan.FromSeconds(Math.Max(1, _planner.LoopSeconds)), stoppingToken);
                }
                catch { /* ignore on shutdown */ }
            }
        }

        private static bool IsLong(string? dir)
        {
            if (dir is null) return true;
            var d = dir.Trim().ToLowerInvariant();
            return d is "long" or "buy";
        }

        private async Task ExecuteOnceAsync(CancellationToken ct)
        {
            // Create a fresh scope and DbContext each pass
            using var scope = _scopeFactory.CreateScope();
            var db = scope.ServiceProvider.GetRequiredService<EmperizerDbContext>();

            var byState = await db.Alerts
                .AsNoTracking()
                .GroupBy(a => a.State)
                .Select(g => new { State = g.Key, Count = g.Count() })
                .ToListAsync(ct);

            var total = byState.Sum(x => x.Count);
            var parts = string.Join(", ", byState.Select(x => $"{x.State}={x.Count}"));
            _log.LogInformation("Lifecycle: alerts total={Total} [{Parts}]", total, parts);

            // --- New sample (read-only) ---
            var newSample = await db.Alerts.AsNoTracking()
                .Where(a => a.State == AlertStates.New)               // <-- was "New"
                .OrderByDescending(a => a.CreatedAt)
                .Take(Math.Max(0, _planner.SampleNew))
                .Select(a => new
                {
                    a.Id,
                    a.Symbol,
                    a.Direction,
                    a.AlertPrice,
                    a.TargetPrice,
                    a.PhantomStop,
                    a.CreatedAt
                })
                .ToListAsync(ct);

            foreach (var a in newSample)
            {
                bool isLong = IsLong(a.Direction);
                decimal threshold = isLong ? a.AlertPrice + _promo.BufferAbs : a.AlertPrice - _promo.BufferAbs;

                var side = isLong ? "Ask" : "Bid";
                _log.LogInformation(
                    "Planner: #{Id} {Sym} {Dir} -> needs {Side} {Op} {Thr} (New → Tracking). Alert={Alert} Stop={Stop} Target={Target} Created={Created}",
                    a.Id, a.Symbol, a.Direction,
                    side, isLong ? ">=" : "<=", threshold,
                    a.AlertPrice, a.PhantomStop, a.TargetPrice, a.CreatedAt);
            }

            // --- Tracking → Active (write path) ---
            var trackingSample = await db.Alerts
                .Where(a => a.State == AlertStates.Tracking)          // <-- was "Tracking"
                .OrderByDescending(a => a.CreatedAt)
                .Take(Math.Max(0, _planner.SampleTracking))
                .ToListAsync(ct);

            bool simulate = _config.GetValue<bool>("Simulation:AutoCross");
            var now = DateTimeOffset.UtcNow;

            foreach (var a in trackingSample)
            {
                bool isLong = IsLong(a.Direction);
                decimal threshold = isLong ? a.AlertPrice + _promo.BufferAbs : a.AlertPrice - _promo.BufferAbs;
                string side = isLong ? "Ask" : "Bid";

                decimal bid = a.AlertPrice, ask = a.AlertPrice;
                if (simulate)
                {
                    if (isLong) ask = threshold; else bid = threshold;
                }

                bool ok = isLong ? (ask >= threshold) : (bid <= threshold);

                if (!ok)
                {
                    _dwellStart.TryRemove(a.Id, out _);
                    _log.LogInformation("Planner: #{Id} {Sym} {Dir} waiting {Side} {Op} {Thr} (Tracking → Active).",
                        a.Id, a.Symbol, a.Direction, side, isLong ? ">=" : "<=", threshold);
                    continue;
                }

                var start = _dwellStart.GetOrAdd(a.Id, _ => now);
                var elapsedMs = (now - start).TotalMilliseconds;

                if (elapsedMs < _promo.DwellMs)
                {
                    _log.LogInformation("Planner: #{Id} {Sym} {Dir} condition true; dwelling {Elapsed}ms/{Need}ms.",
                        a.Id, a.Symbol, a.Direction, (int)elapsedMs, _promo.DwellMs);
                    continue;
                }

                a.State = AlertStates.Active;                          // <-- was "Active"
                await db.SaveChangesAsync(ct);
                _dwellStart.TryRemove(a.Id, out _);

                _log.LogInformation("Promoted: #{Id} {Sym} {Dir} Tracking → Active (thr {Side} {Op} {Thr}, dwell {Need}ms).",
                    a.Id, a.Symbol, a.Direction, side, isLong ? ">=" : "<=", threshold, _promo.DwellMs);
            }
        }
    }
}
