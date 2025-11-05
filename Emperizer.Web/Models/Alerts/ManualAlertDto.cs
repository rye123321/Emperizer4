// Emperizer.Web/Models/Alerts/ManualAlertDto.cs
using System;
using System.ComponentModel.DataAnnotations;

namespace Emperizer.Web.Models.Alerts
{
    // Core direction enum we use inside the server
    public enum TradeDirection { Long = 1, Short = 2 }

    // ---- Request DTO (what the client posts) -----------------------------
    // We accept direction as a string to avoid model-binding edge cases.
    public sealed class ManualAlertRequest
    {
        [Required] public string Symbol { get; set; } = "";

        // Accept strings like "long", "short", "buy", "sell", "L", "S"
        [Required] public string Direction { get; set; } = "";

        [Required] public decimal AlertPrice { get; set; }
        [Required] public decimal TargetPrice { get; set; }
        [Required] public decimal PhantomStop { get; set; }

        // optional (audit only; not required by server)
        public string? Timeframe { get; set; }
        public DateTime? ClickedAt { get; set; }
        public string? Source { get; set; } = "rotator"; // ignored if entity lacks such column
    }

    // ---- Response DTOs ---------------------------------------------------
    public sealed class ManualAlertResponse
    {
        public long AlertId { get; set; }
        public string Symbol { get; set; } = "";
        public TradeDirection Direction { get; set; }
        public string State { get; set; } = "New";

        // Server-authoritative timestamps (UTC)
        public DateTime CreatedAt { get; set; }       // set on first insert
        public DateTime? UpdatedAt { get; set; }      // set on edits; null on first insert
        public DateTime SavedAtUtc { get; set; }      // set on every response (create or update)

        public PriceDisplay Prices { get; set; } = new();

        public sealed class PriceDisplay
        {
            public Scalar Alert { get; set; } = new();
            public Scalar Target { get; set; } = new();
            public Scalar Phantom { get; set; } = new();
        }

        public sealed class Scalar
        {
            public decimal Raw { get; set; }
            public string Display { get; set; } = "";
        }
    }

    public sealed class OverlayStateResponse
    {
        public string Symbol { get; set; } = "";
        public ManualBlock Manual { get; set; } = new();
        public PositionBlock Position { get; set; } = new();

        public sealed class ManualBlock
        {
            public bool Present { get; set; }
            public TradeDirection? Direction { get; set; }
            public string State { get; set; } = "New";
            public ManualAlertResponse.PriceDisplay Prices { get; set; } = new();
        }

        public sealed class PositionBlock
        {
            public bool Present { get; set; }
            // later: entry/stop/trails fields
        }
    }
}
