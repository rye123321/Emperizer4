// Emperizer.Web/Controllers/AlertsManualController.cs
using System;
using System.Globalization;
using System.Linq;
using System.Threading.Tasks;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;

using Emperizer.Web.Models.Alerts; // DTOs

// ⚠️ If your data namespaces differ, change these:
using Emperizer.Data;        // DbContext namespace
using Emperizer.Data.Models; // Entities (Alert, etc.)

namespace Emperizer.Web.Controllers
{
    [ApiController]
    [Route("api/alerts")]
    [Produces("application/json")]

    public class AlertsManualController : ControllerBase
    {
        private readonly EmperizerDbContext _db; // rename if your context differs
        private readonly ILogger<AlertsManualController> _log;

        public AlertsManualController(EmperizerDbContext db, ILogger<AlertsManualController> log)
        {
            _db = db;
            _log = log;
        }


        // POST /api/alerts/manual
        [HttpPost("manual")]
        public async Task<IActionResult> CreateManual([FromBody] ManualAlertRequest req)
        {
            try
            {
                if (req == null)
                    return BadRequest(new { error = "VALIDATION", message = "Body required." });

                var symbol = (req.Symbol ?? "").Trim().ToUpperInvariant();
                if (string.IsNullOrWhiteSpace(symbol) || symbol.Length < 3)
                    return BadRequest(new { error = "UNKNOWN_SYMBOL", message = $"Symbol '{req.Symbol}' is invalid." });

                if (!ParseDirection(req.Direction, out var dir))
                    return BadRequest(new { error = "BAD_DIRECTION", message = "Direction must be Long/Short (or Buy/Sell)." });

                // Fallback instrument metadata (we can wire real metadata later)
                int priceDecimals = symbol.EndsWith("_JPY", StringComparison.OrdinalIgnoreCase) ? 3 : 5;
                decimal pipSize = symbol.EndsWith("_JPY", StringComparison.OrdinalIgnoreCase) ? 0.010m : 0.00010m;
                decimal fracPipSize = pipSize / 10m;

                // Snap to increments
                var alertRaw = Snap(req.AlertPrice, fracPipSize);
                var targetRaw = Snap(req.TargetPrice, fracPipSize);
                var phantomRaw = Snap(req.PhantomStop, fracPipSize);

                // Ordering guardrails
                bool ok =
                    (dir == TradeDirection.Long && targetRaw > alertRaw && alertRaw > phantomRaw) ||
                    (dir == TradeDirection.Short && targetRaw < alertRaw && alertRaw < phantomRaw);

                if (!ok)
                {
                    var msg = dir == TradeDirection.Long
                        ? "Long requires Target > Alert > Phantom."
                        : "Short requires Target < Alert < Phantom.";

                    return BadRequest(new { error = "PRICE_ORDER_INVALID", message = msg });
                }

                var now = DateTime.UtcNow;

                // ============= TRUE UPSERT BY SYMBOL (satisfies UNIQUE(Symbol)) =============
                var existing = await _db.Alerts
                    .Where(a => a.Symbol == symbol)
                    .OrderByDescending(a => a.CreatedAt)
                    .FirstOrDefaultAsync();

                if (existing != null)
                {
                    // Update existing row to be the current manual seed
                    existing.Direction = dir == TradeDirection.Long ? "Buy" : "Sell";
                    existing.AlertPrice = alertRaw;
                    existing.TargetPrice = targetRaw;
                    existing.PhantomStop = phantomRaw;
                    existing.State = "New";        // ensure state is New for manual seed

                    // ✅ stamp edit time; never touch CreatedAt on update
                    existing.UpdatedAt = now;

                    await _db.SaveChangesAsync();
                    _log?.LogInformation("ManualSave update symbol={Symbol} dir={Dir} alert={Alert} target={Target} phantom={Phantom} createdAt={CreatedAt} updatedAt={UpdatedAt} at={AtUtc}",
                        symbol, dir.ToString(), alertRaw, targetRaw, phantomRaw, existing.CreatedAt, existing.UpdatedAt, now);


                    var respUpdated = new ManualAlertResponse
                    {
                        AlertId = existing.Id,
                        Symbol = symbol,
                        Direction = dir,
                        State = existing.State,

                        CreatedAt = existing.CreatedAt,   // unchanged
                        UpdatedAt = now,                   // we just stamped this
                        SavedAtUtc = now,                  // for the UI label

                        Prices = new ManualAlertResponse.PriceDisplay
                        {
                            Alert = new ManualAlertResponse.Scalar { Raw = alertRaw, Display = Format(alertRaw, priceDecimals) },
                            Target = new ManualAlertResponse.Scalar { Raw = targetRaw, Display = Format(targetRaw, priceDecimals) },
                            Phantom = new ManualAlertResponse.Scalar { Raw = phantomRaw, Display = Format(phantomRaw, priceDecimals) }
                        }
                    };

                    return Ok(respUpdated); // 200 OK = updated existing
                }
                else
                {
                    // No row for this symbol yet → insert new
                    var alertEntity = new Alert
                    {
                        Symbol = symbol,
                        Direction = dir == TradeDirection.Long ? "Buy" : "Sell",
                        AlertPrice = alertRaw,
                        TargetPrice = targetRaw,
                        PhantomStop = phantomRaw,
                        State = "New",
                        CreatedAt = now
                        // UpdatedAt left null on create
                    };

                    _db.Alerts.Add(alertEntity);
                    await _db.SaveChangesAsync();
                    _log?.LogInformation("ManualSave new symbol={Symbol} dir={Dir} alert={Alert} target={Target} phantom={Phantom} createdAt={CreatedAt} at={AtUtc}",
                         symbol, dir.ToString(), alertRaw, targetRaw, phantomRaw, alertEntity.CreatedAt, now);


                    var respNew = new ManualAlertResponse
                    {
                        AlertId = alertEntity.Id,
                        Symbol = symbol,
                        Direction = dir,
                        State = "New",

                        CreatedAt = now,       // set on create
                        UpdatedAt = null,      // not set on create
                        SavedAtUtc = now,      // for the UI label

                        Prices = new ManualAlertResponse.PriceDisplay
                        {
                            Alert = new ManualAlertResponse.Scalar { Raw = alertRaw, Display = Format(alertRaw, priceDecimals) },
                            Target = new ManualAlertResponse.Scalar { Raw = targetRaw, Display = Format(targetRaw, priceDecimals) },
                            Phantom = new ManualAlertResponse.Scalar { Raw = phantomRaw, Display = Format(phantomRaw, priceDecimals) }
                        }
                    };

                    return Created($"/api/alerts/{alertEntity.Id}", respNew);
                }
            }
            catch (DbUpdateException ex)
            {
                return StatusCode(500, new { error = "DB_UPDATE", message = ex.GetBaseException().Message });
            }
            catch (Exception ex)
            {
                return StatusCode(500, new { error = "UNEXPECTED", message = ex.GetBaseException().Message });
            }
        }

        // GET /api/alerts/manual/ping
        [HttpGet("manual/ping")]
        public IActionResult ManualPing()
        {
            return Ok(new { ok = true, at = DateTime.UtcNow });
        }

        // GET /api/alerts/overlays/{symbol}
        [HttpGet("overlays/{symbol}")]
        public async Task<IActionResult> GetOverlays([FromRoute] string symbol)
        {
            try
            {
                var sym = (symbol ?? "").Trim().ToUpperInvariant();
                if (sym.Length < 3)
                    return BadRequest(new { error = "UNKNOWN_SYMBOL", message = $"Symbol '{symbol}' is invalid." });

                int priceDecimals = sym.EndsWith("_JPY", StringComparison.OrdinalIgnoreCase) ? 3 : 5;

                var a = await _db.Alerts.AsNoTracking()
                    .Where(x => x.Symbol == sym) // any state; we’ll prefer New
                    .OrderByDescending(x => x.State == "New") // New first
                    .ThenByDescending(x => x.CreatedAt)
                    .FirstOrDefaultAsync();

                var resp = new OverlayStateResponse
                {
                    Symbol = sym,
                    Manual = new OverlayStateResponse.ManualBlock
                    {
                        Present = a != null,
                        Direction = a == null ? null : a.Direction == "Buy" ? TradeDirection.Long : TradeDirection.Short,
                        State = a?.State ?? "New",
                        Prices = a == null
                            ? new ManualAlertResponse.PriceDisplay()
                            : new ManualAlertResponse.PriceDisplay
                            {
                                Alert = new ManualAlertResponse.Scalar { Raw = a.AlertPrice, Display = Format(a.AlertPrice, priceDecimals) },
                                Target = new ManualAlertResponse.Scalar { Raw = a.TargetPrice, Display = Format(a.TargetPrice, priceDecimals) },
                                Phantom = new ManualAlertResponse.Scalar { Raw = a.PhantomStop, Display = Format(a.PhantomStop, priceDecimals) },
                            }
                    },
                    Position = new OverlayStateResponse.PositionBlock { Present = false }
                };

                return Ok(resp);
            }
            catch (Exception ex)
            {
                return StatusCode(500, new { error = "UNEXPECTED", message = ex.GetBaseException().Message });
            }
        }

        // ----------------- helpers -----------------

        private static bool ParseDirection(string? text, out TradeDirection dir)
        {
            dir = TradeDirection.Long;
            var t = (text ?? "").Trim().ToLowerInvariant();
            if (t is "long" or "l" or "buy" or "b") { dir = TradeDirection.Long; return true; }
            if (t is "short" or "s" or "sell" or "x") { dir = TradeDirection.Short; return true; }
            return false;
        }

        private static decimal Snap(decimal value, decimal step)
        {
            if (step <= 0) return value;
            var q = Math.Round(value / step, MidpointRounding.AwayFromZero);
            return q * step;
        }

        private static string Format(decimal price, int decimals)
            => price.ToString("F" + Math.Clamp(decimals, 0, 10), CultureInfo.InvariantCulture);
    }
}
