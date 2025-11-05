using Microsoft.AspNetCore.Mvc.RazorPages;
using Microsoft.Extensions.Hosting;

namespace Emperizer.Web.Pages
{
    public class ControlPanelModel : PageModel
    {
        public string EnvironmentName { get; private set; } = "Development";
        public int DefaultIntervalMs { get; private set; } = 10000;

        private readonly IHostEnvironment _env;
        public ControlPanelModel(IHostEnvironment env) => _env = env;

        public void OnGet()
        {
            EnvironmentName = _env.EnvironmentName;
            DefaultIntervalMs = 10000;
        }
    }
}
