using System;

namespace Emperizer.Data.Models
{
    /// <summary>
    /// Simple key/value store for UI preferences and view state.
    /// The value is stored as JSON text to keep it flexible.
    /// </summary>
    public class UIState
    {
        public int Id { get; set; }

        // e.g., "Rotator.LastSymbol", "ControlPanel.Columns"
        public string Key { get; set; } = "";

        // JSON payload; null if not set
        public string? ValueJson { get; set; }

        // Optional per-user scoping; null = global
        public string? UserId { get; set; }

        public string? Notes { get; set; }

        public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
        public DateTime? UpdatedAt { get; set; }
    }
}
