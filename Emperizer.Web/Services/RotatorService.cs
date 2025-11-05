using System.Collections.Concurrent;
using Emperizer.Data;
using Emperizer.Web.Hubs;
using Microsoft.AspNetCore.SignalR;
using Microsoft.EntityFrameworkCore;

namespace Emperizer.Web.Services
{
    public class RotatorService : BackgroundService
    {
        private readonly IServiceProvider _sp;
        private readonly IHubContext<TickerHub> _hub;
        private readonly ConcurrentDictionary<string, System.Timers.Timer> _timers = new();
        private readonly ConcurrentDictionary<string, decimal> _mid = new();
        private readonly Random _rng = new Random();

        public RotatorService(IServiceProvider sp, IHubContext<TickerHub> hub)
        {
            _sp = sp;
            _hub = hub;
        }

        protected override async Task ExecuteAsync(CancellationToken stoppingToken)
        {
            await Task.Delay(500, stoppingToken);

            using var scope = _sp.CreateScope();
            var db = scope.ServiceProvider.GetRequiredService<EmperizerDbContext>();

            var symbols = await db.Instruments
                .Where(i => i.Active)
                .OrderBy(i => i.InternalSymbol)
                .Select(i => i.InternalSymbol)
                .ToListAsync(stoppingToken);

            if (symbols.Count == 0)
                symbols = new List<string> { "AUD_CAD", "EUR_USD" };

            foreach (var s in symbols)
            {
                _mid[s] = 1.0000m + (decimal)_rng.NextDouble() * 0.01m;

                var timer = new System.Timers.Timer(500);
                timer.AutoReset = true;
                timer.Elapsed += async (_, __) =>
                {
                    var m = _mid[s] + (decimal)(_rng.NextDouble() - 0.5) * 0.0003m;
                    _mid[s] = Math.Max(0.0001m, m);
                    var spread = 0.0001m;
                    var bid = _mid[s] - spread / 2m;
                    var ask = _mid[s] + spread / 2m;

                    await _hub.Clients.All.SendAsync("quote", new
                    {
                        symbol = s,
                        bid,
                        ask,
                        mid = _mid[s],
                        tsUtc = DateTime.UtcNow
                    });
                };
                timer.Start();

                _timers[s] = timer;
            }

            try
            {
                while (!stoppingToken.IsCancellationRequested)
                    await Task.Delay(1000, stoppingToken);
            }
            finally
            {
                foreach (var t in _timers.Values)
                {
                    t.Stop();
                    t.Dispose();
                }
            }
        }
    }
}
