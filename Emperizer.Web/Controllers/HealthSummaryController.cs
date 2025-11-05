using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Emperizer.Data;

namespace Emperizer.Web.Controllers
{
    [ApiController]
    [Route("api/health")]
    public class HealthSummaryController : ControllerBase
    {
        private readonly EmperizerDbContext _db;
        public HealthSummaryController(EmperizerDbContext db) => _db = db;

        // GET /api/health/summary
        [HttpGet("summary")]
        public async Task<IActionResult> GetSummary(CancellationToken ct)
        {
            // Keep it lightweight and read-only
            var instruments = await _db.Instruments.AsNoTracking().LongCountAsync(ct);
            var alerts = await _db.Alerts.AsNoTracking().LongCountAsync(ct);
            var uiStates = await _db.UIStates.AsNoTracking().LongCountAsync(ct);

            return Ok(new
            {
                ok = true,
                serverTimeUtc = DateTime.UtcNow,
                counts = new
                {
                    instruments,
                    alerts,
                    uiStates
                }
            });
        }
    }
}
