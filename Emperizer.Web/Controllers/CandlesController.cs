using System.Globalization;
using Microsoft.AspNetCore.Mvc;
using System.Security.Cryptography;
using System.Text;

namespace Emperizer.Web.Controllers
{
    [ApiController]
    [Route("api/[controller]")]
    public class CandlesController : ControllerBase
    {

        // --- tiny in-memory cache (5s TTL) ---
        private sealed class CacheEntry
        {
            public DateTimeOffset ExpiresAtUtc { get; set; }
            public string ETag { get; set; } = "\"0\"";
            public DateTimeOffset? LastModified { get; set; }
            public object Payload { get; set; } = System.Array.Empty<object>();
        }

        private static readonly System.Collections.Generic.Dictionary<string, CacheEntry> _mem
            = new System.Collections.Generic.Dictionary<string, CacheEntry>();

        private static readonly object _memLock = new object();
        private static readonly TimeSpan _ttl = TimeSpan.FromSeconds(5);


        // === Phase 2 / Step 1: ETag + Last-Modified helpers ===
        private static string BuildETagFromCandles(System.Collections.Generic.IReadOnlyList<Candle> candles)
        {
            // Null-safe local & early exit (prevents CS8602)
            var src = candles ?? System.Array.Empty<Candle>();
            var cnt = src.Count;
            if (cnt == 0) return "\"0\"";

            using var sha = System.Security.Cryptography.SHA256.Create();
            var n = System.Math.Min(10, cnt);

            var sb = new System.Text.StringBuilder(64);
            for (int i = System.Math.Max(0, cnt - n); i < cnt; i++)
            {
                long secs = new System.DateTimeOffset(src[i].Time).ToUnixTimeSeconds();
                decimal cls = src[i].Close;
                sb.Append(secs).Append('|').Append(cls).Append(';');
            }

            var bytes = System.Text.Encoding.UTF8.GetBytes(sb.ToString());
            var hash = sha.ComputeHash(bytes);
            return "\"" + System.Convert.ToHexString(hash) + "\""; // quoted per RFC
        }

        private static DateTimeOffset? GetLastModifiedFromCandles(IReadOnlyList<Candle> candles)
        {
            if (candles == null || candles.Count == 0) return null;
            var last = candles[candles.Count - 1];
            return new DateTimeOffset(last.Time).ToUniversalTime();
        }

        // GET /api/candles?symbol=AUD_CAD&tf=M1&count=500[&page=0]
        // Supported tf values: M1, M5, M15, H1, H4, D1, W1
        // page: 0 = live (most recent), 1 = one page back, etc.
        [HttpGet]
        public IActionResult Get([FromQuery] string symbol = "AUD_CAD",
                                 [FromQuery] string tf = "M1",
                                 [FromQuery] int count = 300,
                                 [FromQuery] int page = 0)
        {
            if (string.IsNullOrWhiteSpace(symbol))
                symbol = "AUD_CAD";

            tf = (tf ?? "M1").Trim().ToUpperInvariant();
            if (count < 1) count = 1;
            if (count > 5000) count = 5000;

            var period = ParseTimeframe(tf);
            if (period == TimeSpan.Zero)
                return BadRequest("Unsupported timeframe. Use one of: M1, M5, M15, H1, H4, D1, W1");

            // Deterministic seed per (symbol, tf)
            var seed = symbol.ToUpperInvariant().GetHashCode() ^ tf.GetHashCode();
            var rng = new Random(seed);

            // Snap to current closed candle boundary in UTC
            var now = DateTime.UtcNow;
            // Clamp page and compute starting point for the requested page
            if (page < 0) page = 0;
            if (page > 100000) page = 100000; // hard safety cap

            var start = AlignToPeriodEnd(now, period).AddTicks(-period.Ticks * (count - 1));

            // Shift back by `page * count` bars (page=0 => no shift, page=1 => one page back, etc.)
            var pageShiftTicks = period.Ticks * (long)count * (long)page;
            if (pageShiftTicks != 0)
                start = start.AddTicks(-pageShiftTicks);

            var list = new List<Candle>(capacity: count);
            var price = GuessStartPrice(symbol);
            var precision = GuessPrecision(symbol);

            var t = start;
            for (int i = 0; i < count; i++)
            {
                // Small random drift relative to TF
                var baseStep = (decimal)(rng.NextDouble() - 0.5) * 0.002m; // ±0.2%
                if (period.TotalMinutes <= 1) baseStep *= 0.5m; // quieter on M1
                if (period.TotalHours >= 1) baseStep *= 2.0m;  // a bit louder on long TF

                var open = price;
                var close = Math.Max(0.00001m, open + baseStep);
                var hiWick = (decimal)rng.NextDouble() * baseStep * 0.8m + Math.Abs(baseStep) * 0.6m;
                var loWick = (decimal)rng.NextDouble() * baseStep * 0.8m + Math.Abs(baseStep) * 0.6m;

                var high = Math.Max(open, close) + Math.Abs(hiWick);
                var low = Math.Min(open, close) - Math.Abs(loWick);

                list.Add(new Candle
                {
                    Time = t,
                    Open = Math.Round(open, precision),
                    High = Math.Round(high, precision),
                    Low = Math.Round(low, precision),
                    Close = Math.Round(close, precision),
                    Volume = rng.Next(10, 500)
                });

                price = close;
                t = t + period;
            }

            // Shape the front-end expects
            var payload = list.Select(c => new
            {
                time = c.Time.ToString("o", CultureInfo.InvariantCulture), // ISO 8601
                open = c.Open,
                high = c.High,
                low = c.Low,
                close = c.Close,
                spread = Math.Round(c.High - c.Low, precision), // NEW: range per bar
                volume = c.Volume
            });

            // === Phase 2 / Step 1: ETag + Last-Modified ===
            var lastMod = GetLastModifiedFromCandles(list);
            var etag = BuildETagFromCandles(list);

            // If-None-Match → 304 if ETag matches
            if (!string.IsNullOrEmpty(Request.Headers["If-None-Match"]))
            {
                var inm = Request.Headers["If-None-Match"].ToString();
                if (string.Equals(inm, etag, StringComparison.Ordinal))
                {
                    Response.Headers["ETag"] = etag;
                    if (lastMod != null) Response.Headers["Last-Modified"] = lastMod.Value.ToString("R");
                    return StatusCode(StatusCodes.Status304NotModified);
                }
            }
            // If-Modified-Since → 304 if not changed since that time
            else if (!string.IsNullOrEmpty(Request.Headers["If-Modified-Since"]) && lastMod != null)
            {
                if (DateTimeOffset.TryParse(Request.Headers["If-Modified-Since"], out var ims))
                {
                    if (lastMod <= ims.ToUniversalTime())
                    {
                        Response.Headers["ETag"] = etag;
                        Response.Headers["Last-Modified"] = lastMod.Value.ToString("R");
                        return StatusCode(StatusCodes.Status304NotModified);
                    }
                }
            }

            // Send validators + body
            Response.Headers["ETag"] = etag;
            if (lastMod != null) Response.Headers["Last-Modified"] = lastMod.Value.ToString("R");
            return Ok(payload);
        }

        private static TimeSpan ParseTimeframe(string tf)
        {
            return tf switch
            {
                "M1" => TimeSpan.FromMinutes(1),
                "M5" => TimeSpan.FromMinutes(5),
                "M15" => TimeSpan.FromMinutes(15),
                "H1" => TimeSpan.FromHours(1),
                "H4" => TimeSpan.FromHours(4),
                "D1" => TimeSpan.FromDays(1),
                "W1" => TimeSpan.FromDays(7),
                _ => TimeSpan.Zero
            };
        }

        private static DateTime AlignToPeriodEnd(DateTime utc, TimeSpan period)
        {
            // Snap down to the last closed candle boundary
            var ticks = utc.Ticks - (utc.Ticks % period.Ticks);
            return new DateTime(ticks, DateTimeKind.Utc);
        }

        private static int GuessPrecision(string symbol)
        {
            var s = symbol.ToUpperInvariant();
            if (s.Contains("JPY")) return 3;
            if (s.Contains("_")) return 5;  // e.g., AUD_USD → 5 dp
            return 2;                          // indices/stocks
        }

        private static decimal GuessStartPrice(string symbol)
        {
            var s = symbol.ToUpperInvariant();
            if (s.Contains("JPY")) return 150.000m;
            if (s.Contains("AUD") && s.Contains("USD")) return 0.65000m;
            if (s.Contains("AUD") && s.Contains("CAD")) return 0.90000m;
            if (s.Contains("EUR") && s.Contains("USD")) return 1.10000m;
            if (s.Contains("GBP") && s.Contains("USD")) return 1.25000m;
            return 100.00m;
        }

        private sealed class Candle
        {
            public DateTime Time { get; set; }
            public decimal Open { get; set; }
            public decimal High { get; set; }
            public decimal Low { get; set; }
            public decimal Close { get; set; }
            public long Volume { get; set; }
        }
    }
}
