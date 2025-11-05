using System;

namespace Emperizer.Data.Models
{
    // Canonical vocab for Alert.State values.
    // Keeping string constants (not an enum) so EF mapping and existing DB rows remain unchanged.
    public static class AlertStates
    {
        public const string New = "New";
        public const string Tracking = "Tracking";
        public const string Active = "Active";
        public const string Triggered = "Triggered";
        public const string Executed = "Executed";
        public const string Aborted = "Aborted";
        public const string Closed = "Closed";
    }

    // Canonical vocab for Alert.Outcome values (nullable until exit).
    public static class AlertOutcomes
    {
        public const string Target = "Target";
        public const string Stopped = "Stopped";
        public const string Cancelled = "Cancelled";
        // You can add more as needed later (e.g., "Manual", "Timeout") without touching the DB schema.
    }

    public class Alert
    {
        public int Id { get; set; }

        public string Symbol { get; set; } = string.Empty;

        // "Long" or "Short"
        public string Direction { get; set; } = "Long";

        public decimal AlertPrice { get; set; }
        public decimal TargetPrice { get; set; }
        public decimal PhantomStop { get; set; }

        // Use canonical strings to avoid typos across services/controllers.
        // Existing rows that already contain "New"/"Tracking"/"Active" still work with no migration needed.
        public string State { get; set; } = AlertStates.New;

        // --- exit fields (nullable until the alert exits) ---
        public decimal? ExitPrice { get; set; }  // actual price at exit
        public string? ExitReason { get; set; }  // typically "Target" | "Stop"
        public DateTime? ExitedAt { get; set; }  // when it exited

        // --- analytics/outcome (nullable; present in DB via AddOutcomeToAlerts migrations) ---
        // Use AlertOutcomes.* constants wherever you set Outcome.
        public string? Outcome { get; set; } // "Target" | "Stopped" | "Cancelled" | etc.

        // Timestamps (UTC)
        public DateTime CreatedAt { get; set; } = DateTime.UtcNow;  // set once on create
        public DateTime? UpdatedAt { get; set; }                    // set on later edits

    }
}
