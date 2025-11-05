using System;
using System.IO;
using System.Reflection;
using Microsoft.AspNetCore.Mvc;

namespace Emperizer.Web.Controllers
{
    [ApiController]
    [Route("api/health/version")]
    public class HealthVersionController : ControllerBase
    {
        [HttpGet]
        public IActionResult Get()
        {
            var asm = Assembly.GetExecutingAssembly();

            // AssemblyInformationalVersion (preferred, includes git hash if set)
            var infoVer = asm.GetCustomAttribute<AssemblyInformationalVersionAttribute>()?.InformationalVersion;

            // Fallbacks
            var fileVer = asm.GetCustomAttribute<AssemblyFileVersionAttribute>()?.Version;
            var asmVer = asm.GetName().Version?.ToString();

            // Physical DLL timestamp (useful in Dev)
            var location = asm.Location;
            DateTime? fileUtc = null;
            try
            {
                if (!string.IsNullOrWhiteSpace(location) && System.IO.File.Exists(location))
                {
                    fileUtc = System.IO.File.GetLastWriteTimeUtc(location);
                }
            }
            catch { /* read-only best effort */ }

            var env = Environment.GetEnvironmentVariable("ASPNETCORE_ENVIRONMENT") ?? "Unknown";

            var payload = new
            {
                env,
                version = new
                {
                    informational = infoVer,
                    file = fileVer,
                    assembly = asmVer
                },
                binary = new
                {
                    path = location,
                    lastWriteUtc = fileUtc
                }
            };

            return Ok(payload);
        }
    }
}
