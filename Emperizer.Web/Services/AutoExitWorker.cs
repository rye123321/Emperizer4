// File: Emperizer.Web/Services/AutoExitWorker.cs
using System;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Emperizer.Data;
using Emperizer.Web.Options;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace Emperizer.Web.Services
{
    /// <summary>
    /// Minimal simulation exit worker:
    /// - If Simulation.AutoExit == true, every N seconds:
    ///     - Pick ONE "Active" alert (oldest first) and mark it exited (ExitPrice = AlertPrice, ExitReason = "Target").
    ///     - Also set Outcome = "Target" so analytics don't depend on fallbacks.
    ///     - Then flip State = "Exited".
    /// </summary>
    public sealed class AutoExitWorker : BackgroundService
    {
        private readonly IServiceProvider _sp;
        private readonly ILogger<AutoExitWorker> _log;
        private readonly TimeSpan _loop;
        private readonly IOptionsMonitor<SimulationOptions> _sim; // using monitor keeps reads "live"

        public AutoExitWorker(
            IServiceProvider sp,
            ILogger<AutoExitWorker> log,
            IOptionsMonitor<SimulationOptions> sim)
        {
            _sp = sp;
            _log = log;
            _sim = sim;
            _loop = TimeSpan.FromSeconds(5);
        }

        protected override async Task ExecuteAsync(CancellationToken stoppingToken)
        {
            _log.LogInformation("AutoExitWorker started (loop {LoopSeconds}s)", _loop.TotalSeconds);

            while (!stoppingToken.IsCancellationRequested)
            {
                try
                {
                    if (_sim.CurrentValue.AutoExit)
                    {
                        using var scope = _sp.CreateScope();
                        var db = scope.ServiceProvider.GetRequiredService<EmperizerDbContext>();

                        // Oldest ACTIVE alert
                        var a = await db.Alerts
                            .Where(x => x.State == "Active")
                            .OrderBy(x => x.CreatedAt)
                            .FirstOrDefaultAsync(stoppingToken);

                        if (a != null)
                        {
                            if (a.ExitedAt == null || a.ExitPrice == null)
                            {
                                // Sim behavior: exit at the alert price as if Target hit
                                a.ExitPrice = a.AlertPrice;
                                a.ExitReason = "Target";         // simple sim reason
                                a.Outcome = "Target";            // <-- IMPORTANT analytics field
                                a.ExitedAt = DateTime.UtcNow;

                                _log.LogInformation(
                                    "AutoExit: closing #{Id} {Sym} @ {Price} (Reason={Reason}, Outcome={Outcome})",
                                    a.Id, a.Symbol, a.ExitPrice, a.ExitReason, a.Outcome);
                            }

                            a.State = "Exited";

                            await db.SaveChangesAsync(stoppingToken);
                            _log.LogInformation("AutoExit: closed #{Id} {Sym} → Exited.", a.Id, a.Symbol);
                        }
                    }
                }
                catch (Exception ex)
                {
                    _log.LogError(ex, "AutoExit loop error");
                }

                try { await Task.Delay(_loop, stoppingToken); } catch { /* ignore */ }
            }
        }
    }
}

