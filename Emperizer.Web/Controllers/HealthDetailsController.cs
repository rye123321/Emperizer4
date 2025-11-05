using System;
using System.Diagnostics;             // + uptimeSeconds
using System.Net.Http;
using System.Threading.Tasks;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.Logging;
using Emperizer.Data;                 // DbContext
using Microsoft.EntityFrameworkCore;  // CountAsync()

namespace Emperizer.Web.Controllers
{
    [ApiController]
    [Route("api/health/details")]
    public class HealthDetailsController : ControllerBase
    {
        private readonly ILogger<HealthDetailsController> _logger;
        private readonly IHttpClientFactory _hcf;
        private readonly EmperizerDbContext _db; // injected DbContext

        private const string BaseUrl = "http://127.0.0.1:7293";

        public HealthDetailsController(
            ILogger<HealthDetailsController> logger,
            IHttpClientFactory hcf,
            EmperizerDbContext db)
        {
            _logger = logger;
            _hcf = hcf;
            _db = db;
        }

        // Accepts probeDb as string so both ?probeDb=1 and ?probeDb=true work
        [HttpGet]
        public async Task<IActionResult> Get([FromQuery] string? probeDb = null)
        {
            var env = Environment.GetEnvironmentVariable("ASPNETCORE_ENVIRONMENT") ?? "Unknown";

            var root = await ProbeAsync("/");
            var panel = await ProbeAsync("/ControlPanel");
            var rotator = await ProbeAsync("/Rotator");
            var health = await ProbeAsync("/api/health");
            var summary = await ProbeAsync("/api/health/summary");

            // uptime since process start (seconds, rounded)
            var startUtc = Process.GetCurrentProcess().StartTime.ToUniversalTime();
            var uptimeSeconds = (int)Math.Round((DateTime.UtcNow - startUtc).TotalSeconds);

            object? dbPulse = null;
            if (IsTruthy(probeDb))
            {
                try
                {
                    // safe counts only (READ-ONLY)
                    var instrumentCount = await _db.Instruments.CountAsync();
                    var alertCount = await _db.Alerts.CountAsync();

                    dbPulse = new
                    {
                        instrumentCount,
                        alertCount
                    };
                }
                catch (Exception ex)
                {
                    _logger.LogError(ex, "DB probe failed");
                    dbPulse = "error";
                }
            }

            var payload = new
            {
                time = DateTime.UtcNow,  // UTC for consistency
                env,
                uptimeSeconds,
                probes = new
                {
                    root,
                    panel,
                    rotator,
                    health,
                    summary
                },
                db = dbPulse
            };

            return Ok(payload);
        }

        private async Task<int> ProbeAsync(string path)
        {
            try
            {
                var hc = _hcf.CreateClient();
                hc.Timeout = TimeSpan.FromSeconds(3);
                var resp = await hc.GetAsync($"{BaseUrl}{path}");
                return (int)resp.StatusCode;
            }
            catch (Exception ex)
            {
                _logger.LogDebug(ex, "Probe failed for {Path}", path);
                return 0; // no HTTP code
            }
        }

        private static bool IsTruthy(string? s)
        {
            if (string.IsNullOrWhiteSpace(s)) return false;
            switch (s.Trim().ToLowerInvariant())
            {
                case "1":
                case "true":
                case "t":
                case "yes":
                case "y":
                case "on":
                    return true;
                default:
                    return false;
            }
        }
    }
}

