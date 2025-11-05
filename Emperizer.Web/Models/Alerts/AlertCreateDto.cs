namespace Emperizer.Web.Models.Alerts
{
    // Minimal request payload for creating an alert
    public class AlertCreateDto
    {
        public string Symbol { get; set; } = "";
        public string Direction { get; set; } = "";   // "Long" or "Short"
        public string AlertPrice { get; set; } = "";
        public string TargetPrice { get; set; } = "";
        public string PhantomStop { get; set; } = "";
    }
}
