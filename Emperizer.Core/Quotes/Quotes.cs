using System;

namespace Emperizer.Core.Quotes
{
    public class Quote
    {
        public string Symbol { get; init; } = "";
        public decimal Bid { get; init; }
        public decimal Ask { get; init; }
        public DateTime TsUtc { get; init; }
    }
}
