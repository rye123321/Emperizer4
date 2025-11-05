using System.Text.Json;
using Emperizer.Data;
using Emperizer.Data.Models;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace Emperizer.Web.Controllers;

[ApiController]
[Route("api/uistate")]
public class UiStateController : ControllerBase
{
    private readonly EmperizerDbContext _db;
    public UiStateController(EmperizerDbContext db) => _db = db;

    // POST /api/uistate
    // body: { key: "rotator:AUD_CAD", value: { direction:"Buy", alertPrice:"0.8758", targetPrice:"0.9222", phantomStop:"0.8514" } }
    public record SaveDto(string Key, object? Value);

    [HttpPost]
    public async Task<IActionResult> Save([FromBody] SaveDto dto)
    {
        if (string.IsNullOrWhiteSpace(dto.Key)) return BadRequest("key required");

        var userId = User?.Identity?.IsAuthenticated == true ? User.Identity!.Name : null;

        var json = dto.Value switch
        {
            null => "{}",
            string s => s,
            _ => JsonSerializer.Serialize(dto.Value)
        };

        var row = await _db.UIStates.FirstOrDefaultAsync(x => x.Key == dto.Key && x.UserId == userId);
        if (row == null)
        {
            row = new UIState
            {
                Key = dto.Key,
                UserId = userId,
                ValueJson = json,
                CreatedAt = DateTime.UtcNow,
                UpdatedAt = DateTime.UtcNow
            };
            _db.UIStates.Add(row);
        }
        else
        {
            row.ValueJson = json;
            row.UpdatedAt = DateTime.UtcNow;
        }

        await _db.SaveChangesAsync();
        return Ok(new { ok = true });
    }

    // GET /api/uistate/rotator:AUD_CAD  -> returns JSON saved, or 404 if missing
    [HttpGet("{key}")]
    public async Task<IActionResult> Get(string key)
    {
        var userId = User?.Identity?.IsAuthenticated == true ? User.Identity!.Name : null;

        var row = await _db.UIStates
            .AsNoTracking()
            .FirstOrDefaultAsync(x => x.Key == key && x.UserId == userId);

        if (row == null) return NotFound();

        return Content(row.ValueJson ?? "{}", "application/json");
    }
}
