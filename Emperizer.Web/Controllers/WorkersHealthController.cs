using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;

namespace Emperizer.Web.Controllers
{
    [ApiController]
    [Route("api/health/workers")]
    public class WorkersHealthController : ControllerBase
    {
        private readonly ILogger<WorkersHealthController> _logger;
        private readonly IConfiguration _config;
        private readonly IEnumerable<IHostedService> _hostedServices;

        public WorkersHealthController(
            ILogger<WorkersHealthController> logger,
            IConfiguration config,
            IEnumerable<IHostedService> hostedServices)
        {
            _logger = logger;
            _config = config;
            _hostedServices = hostedServices;
        }

        [HttpGet]
        public IActionResult Get()
        {
            var env = Environment.GetEnvironmentVariable("ASPNETCORE_ENVIRONMENT") ?? "Unknown";

            // Mirror Program.cs logic: Testing:DisableWorkers=true => workers disabled
            var disableWorkers = _config.GetValue<bool>("Testing:DisableWorkers");
            var workersEnabled = !disableWorkers;

            // List currently registered hosted services (type names only; read-only)
            var services = _hostedServices
                .Select(s => s.GetType().FullName ?? s.GetType().Name)
                .OrderBy(n => n)
                .ToArray();

            // If workers are disabled by config, services may still be empty (expected)
            var payload = new
            {
                env,
                workersEnabled,
                registeredServiceCount = services.Length,
                registeredServices = services
            };

            return Ok(payload);
        }
    }
}

