using Microsoft.AspNetCore.Mvc.RazorPages;

namespace Emperizer.Web.Pages
{
    public class IndexModel : PageModel
    {
        public string UtcNowIso { get; private set; } = "";
        public string EnvironmentName { get; private set; } = "";

        // No DI here on purpose—keeps the PageModel simple and avoids constructor errors.
        public void OnGet()
        {
            UtcNowIso = System.DateTime.UtcNow.ToString("yyyy-MM-ddTHH:mm:ssZ");
            EnvironmentName = System.Environment.GetEnvironmentVariable("ASPNETCORE_ENVIRONMENT") ?? "Production";
        }
    }
}
