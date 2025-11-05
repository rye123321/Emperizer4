using Microsoft.AspNetCore.Mvc;
using System.Text;
using System.Collections.Concurrent;

namespace Emperizer.Web.Controllers
{
    [ApiController]
    [Route("api/quotes")]
    public class QuotesController : ControllerBase
    {
        [HttpGet("stream/{symbol}")]
        public async Task Stream(string symbol)
        {
            // Set header safely (avoids ASP0019 warning)
            Response.ContentType = "text/event-stream";

            var feed = new Emperizer.Core.Quotes.MockQuoteFeed(symbol, 1.0000m);
            var queue = new BlockingCollection<Emperizer.Core.Quotes.Quote>();

            feed.OnQuote += q => queue.Add(q);
            feed.Start();

            try
            {
                foreach (var q in queue.GetConsumingEnumerable())
                {
                    var line = $"data: {{\"symbol\":\"{q.Symbol}\",\"bid\":{q.Bid},\"ask\":{q.Ask},\"ts\":\"{q.TsUtc:o}\"}}\n\n";
                    var bytes = Encoding.UTF8.GetBytes(line);
                    await Response.Body.WriteAsync(bytes);
                    await Response.Body.FlushAsync();
                    await Task.Delay(10);
                }
            }
            finally
            {
                feed.Stop();
                queue.CompleteAdding();
            }
        }
    }
}
