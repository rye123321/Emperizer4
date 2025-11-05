namespace Emperizer.Web.Options;

using System.ComponentModel.DataAnnotations;

public class AlertPlannerOptions
{
    // how often the lifecycle loop sleeps
    [Range(1, 60)]
    public int LoopSeconds { get; set; } = 2;

    // tiny samples to log for visibility
    [Range(0, 50)]
    public int SampleNew { get; set; } = 3;

    [Range(0, 50)]
    public int SampleTracking { get; set; } = 3;
}
