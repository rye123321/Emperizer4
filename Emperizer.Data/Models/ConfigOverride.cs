using System;

namespace Emperizer.Data.Models
{
    public class ConfigOverride
    {
        public int Id { get; set; }

        // FK → Instruments (one optional override row per instrument)
        public int InstrumentId { get; set; }
        public Instrument Instrument { get; set; } = null!;

        // Any NULL means “use global default”
        public decimal? AllocationPct { get; set; }          // e.g., 0.02 = 2%
        public int? MaxUnitsPerTrade { get; set; }
        public decimal? MaxOpenRisk { get; set; }            // e.g., 0.05 = 5% of equity
        public decimal? BufferPips { get; set; }             // pips buffer for entry
        public int? DebounceTicks { get; set; }          // ticks to confirm
        public decimal? Trail1Pct { get; set; }              // 0.40 in spec
        public decimal? Trail2Pct { get; set; }              // 0.90 in spec

        public string? SwingMethod { get; set; }            // "ZigZag" / "Fractal" / etc.
        public string? SwingParamsJson { get; set; }        // JSON blob for method params

        public bool Enabled { get; set; } = true;

        public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
        public DateTime? UpdatedAt { get; set; }
    }
}
