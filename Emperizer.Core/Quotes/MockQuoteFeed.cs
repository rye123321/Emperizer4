using System;

namespace Emperizer.Core.Quotes
{
    // Emits a quote roughly every 250ms with a tiny random-walk mid price.
    public class MockQuoteFeed
    {
        private readonly string _symbol;
        private decimal _mid;
        private readonly System.Timers.Timer _timer;  // fully-qualified; avoids ambiguity

        public event Action<Quote>? OnQuote;

        public MockQuoteFeed(string symbol, decimal startMid = 1.0000m)
        {
            _symbol = symbol;
            _mid = startMid;

            _timer = new System.Timers.Timer(250);
            _timer.AutoReset = true;
            _timer.Elapsed += (_, __) => Tick();
        }

        public void Start() => _timer.Start();
        public void Stop() => _timer.Stop();

        private void Tick()
        {
            var rnd = Random.Shared.Next(-3, 4); // -3..3
            _mid += rnd * 0.0001m;
            if (_mid <= 0) _mid = 1.0000m;

            const decimal spread = 0.0002m;
            var bid = Math.Round(_mid - spread / 2, 5, MidpointRounding.AwayFromZero);
            var ask = Math.Round(_mid + spread / 2, 5, MidpointRounding.AwayFromZero);

            OnQuote?.Invoke(new Quote
            {
                Symbol = _symbol,
                Bid = bid,
                Ask = ask,
                TsUtc = DateTime.UtcNow
            });
        }
    }
}
