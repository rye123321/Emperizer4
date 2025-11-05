namespace Emperizer.Web.Options
{
    public sealed class PlannerOptions
    {
        // % cushion above/below the alert price (e.g. 0.0002 = 2 bps = 0.02%)
        public double BufferPercent { get; set; } = 0.0002;

        // Optional absolute buffer (same units as price). If > 0 it overrides BufferPercent.
        public double BufferAbsolute { get; set; } = 0.0;

        // Require the price to remain beyond the threshold for this many seconds (planner message only).
        public int DebounceSeconds { get; set; } = 3;

        // Cap how many “New” alerts we log each sweep (keeps Output tidy)
        public int PlannerSample { get; set; } = 25;
    }
}

