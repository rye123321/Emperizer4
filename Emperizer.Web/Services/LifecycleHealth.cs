using System;

namespace Emperizer.Web.Services
{
    /// <summary>
    /// Simple in-memory heartbeat for background services.
    /// </summary>
    public sealed class LifecycleHealth
    {
        public bool Running { get; private set; }
        public DateTime? LastTickUtc { get; private set; }

        /// <summary>
        /// Mark the service as running (used on startup, before first tick).
        /// </summary>
        public void MarkRunning() => Running = true;

        /// <summary>
        /// Record a heartbeat and ensure the running flag is true.
        /// </summary>
        public void MarkTick()
        {
            Running = true;
            LastTickUtc = DateTime.UtcNow;
        }

        /// <summary>
        /// Mark the service as stopped.
        /// </summary>
        public void MarkStopped() => Running = false;

        /// <summary>
        /// Lightweight DTO for the health endpoint.
        /// </summary>
        public object ToDto() => new
        {
            running = Running,
            // Let System.Text.Json serialize DateTime? → ISO 8601 or null
            lastTickUtc = LastTickUtc
        };
    }
}
