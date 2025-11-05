using System;

namespace Emperizer.Data.Models
{
    // Append-only audit log for config changes (global or per-instrument)
    public class ConfigAudit
    {
        public int Id { get; set; }

        // "Global" or "Instrument"
        public string Scope { get; set; } = "Global";

        // Nullable for global changes; set for instrument overrides
        public int? InstrumentId { get; set; }

        // Field name that changed (e.g., "BufferPips", "Trail1Pct")
        public string Field { get; set; } = string.Empty;

        // Store as strings for simplicity; values are small
        public string? OldValue { get; set; }
        public string? NewValue { get; set; }

        // Optional context
        public string? Reason { get; set; }        // “tuning for AUD_CAD”
        public string? ChangedBy { get; set; }     // “admin”, “system”, etc.
        public string? CorrelationId { get; set; } // group multiple changes (one Save)

        // Versioning if you want to bump a config version
        public string? ConfigVersion { get; set; }

        public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
    }
}
