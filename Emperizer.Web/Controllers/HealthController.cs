using Microsoft.AspNetCore.Mvc;
using Emperizer.Web.Services;
using System;
using System.Reflection;
// (optional usings from your current file kept for safety)
using Microsoft.EntityFrameworkCore;
using System.IO;

namespace Emperizer.Web.Controllers
{
    // We expose two base routes (no duplicates):
    //   /api/health
    //   /health
    [ApiController]
    [Route("api/[controller]")] // -> /api/health
    [Route("health")]           // -> /health
    public class HealthController : ControllerBase
    {
        private readonly LifecycleHealth _health;

        public HealthController(LifecycleHealth health)
        {
            _health = health;
        }

        // GET /api/health
        // GET /health
        [HttpGet] // relative to both class routes
        public IActionResult Get()
        {
            return Ok(new
            {
                ok = true,
                at = DateTime.UtcNow,
                lifecycle = new
                {
                    running = _health.Running,
                    lastTickUtc = _health.LastTickUtc
                }
            });
        }

        // GET /api/health/ping
        // GET /health/ping
        // Single relative attribute -> two endpoints (one per base)
        [HttpGet("ping")]
        public IActionResult Ping()
        {
            return Ok(new
            {
                ok = true,
                at = DateTime.UtcNow,
                lifecycle = new
                {
                    running = _health.Running,
                    lastTickUtc = _health.LastTickUtc
                }
            });
        }

        // Absolute routes below are NOT affected by the class routes.
        // They answer exactly at /healthz and /version.

        // GET /healthz
        [HttpGet("/healthz")]
        public IActionResult Healthz([FromServices] IWebHostEnvironment env)
        {
            return Ok(new
            {
                ok = true,
                env = env.EnvironmentName,
                time = DateTime.UtcNow
            });
        }

        // GET /version
        [HttpGet("/version")]
        public IActionResult Version()
        {
            var asm = typeof(Program).Assembly;
            var info =
                asm.GetCustomAttribute<AssemblyInformationalVersionAttribute>()?.InformationalVersion
                ?? asm.GetName().Version?.ToString()
                ?? "unknown";

            return Ok(new { version = info });
        }
    }
}
