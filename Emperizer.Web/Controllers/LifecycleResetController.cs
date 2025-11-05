using System.Threading;
using System.Threading.Tasks;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Emperizer.Data;

namespace Emperizer.Web.Controllers
{
    [ApiController]
    [Route("api/lifecycle/admin")]
    public class LifecycleResetController : ControllerBase
    {
        private readonly EmperizerDbContext _db;

        public LifecycleResetController(EmperizerDbContext db) => _db = db;

        /// <summary>
        /// TEST-ONLY: Force an alert back to New for repeatable demos.
        /// Body: { "id": 2 }
        /// </summary>
        [HttpPost("reset-to-new")]
        public async Task<IActionResult> ResetToNew([FromBody] ResetRequest req, CancellationToken ct)
        {
            if (req is null || req.Id <= 0) return BadRequest("Missing id.");
            var a = await _db.Alerts.FirstOrDefaultAsync(x => x.Id == req.Id, ct);
            if (a == null) return NotFound($"Alert {req.Id} not found.");

            var was = a.State;
            a.State = "New";
            await _db.SaveChangesAsync(ct);

            return Ok(new { id = a.Id, symbol = a.Symbol, from = was, to = a.State });
        }

        public sealed class ResetRequest
        {
            public int Id { get; set; }
        }
    }
}
