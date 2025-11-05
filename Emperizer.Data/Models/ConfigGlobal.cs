namespace Emperizer.Data.Models;

public class ConfigGlobal
{
    public int Id { get; set; } = 1;
    public decimal AllocationPct { get; set; } = 1m;
    public int MaxUnitsPerTrade { get; set; } = 100000;
    public decimal MaxOpenRisk { get; set; } = 2m;
    public decimal BufferPips { get; set; } = 0.2m;
    public int DebounceTicks { get; set; } = 2;
    public decimal Trail1Pct { get; set; } = 0.40m;
    public decimal Trail2Pct { get; set; } = 0.90m;
    public string SwingMethod { get; set; } = "ZigZag";
    public string SwingParamsJson { get; set; } = "{\"MinSwingPips\":2}";
    public string ConfigVersion { get; set; } = "v0.1";
}
