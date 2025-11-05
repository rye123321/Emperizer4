namespace Emperizer.Data.Models;

public class Instrument
{
    public int Id { get; set; }
    public string InternalSymbol { get; set; } = string.Empty;
    public string BrokerSymbol { get; set; } = string.Empty;
    public bool Active { get; set; } = true;
    public int PriceDecimals { get; set; } = 5;
    public decimal PipSize { get; set; } = 0.0001m;
    public decimal TickSize { get; set; } = 0.0001m;
    public int LotStep { get; set; } = 1;
    public string? Notes { get; set; }
    public DateTime UpdatedAt { get; set; } = DateTime.UtcNow;
    public string? UpdatedBy { get; set; }
}
