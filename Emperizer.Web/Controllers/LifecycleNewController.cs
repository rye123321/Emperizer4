using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Emperizer.Data;
using Emperizer.Data.Models; // <-- AlertStates

namespace Emperizer.Web.Controllers
{
    [ApiController]
    [Route("api/lifecycle/new")]
    public class LifecycleNewController : ControllerBase
    {
        private readonly EmperizerDbContext _db;
        public LifecycleNewController(EmperizerDbContext db) => _db = db;

        // GET /api/lifecycle/new?take=20
        [HttpGet]
        public async Task<IActionResult> Get([FromQuery] int take = 20, CancellationToken ct = default)
        {
            if (take <= 0) take = 20;
            if (take > 200) take = 200;

            var items = await _db.Alerts
                .AsNoTracking()
                .Where(a => a.State == AlertStates.New)    // was "New"
                .OrderByDescending(a => a.CreatedAt)
                .Take(take)
                .Select(a => new
                {
                    a.Id,
                    a.Symbol,
                    a.Direction,
                    a.AlertPrice,
                    a.TargetPrice,
                    a.PhantomStop,
                    a.State,
                    a.CreatedAt
                })
                .ToListAsync(ct);

            return Ok(new { count = items.Count, items });
        }
    }
}
