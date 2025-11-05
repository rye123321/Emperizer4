// Program.cs — Emperizer.Web (robust browser open/close + console & VS Output banner)

using Emperizer.Data;                  // DbContext
using Emperizer.Web.Options;           // AlertPlannerOptions, SimulationOptions, TestingOptions
using Emperizer.Web.Services;          // LifecycleHealth, AlertLifecycleService, AutoExitWorker
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using System.Diagnostics;

var builder = WebApplication.CreateBuilder(args);

// ---- Logging: show in console AND VS Output → Debug ----
builder.Logging.ClearProviders();
builder.Logging.AddSimpleConsole(o =>
{
    o.SingleLine = true;
    o.TimestampFormat = "HH:mm:ss ";
});
builder.Logging.AddDebug();                 // route LogInformation to VS Output (Debug)
builder.Logging.SetMinimumLevel(LogLevel.Information);

// ---- MVC/Razor + API ----
builder.Services.AddControllers();
builder.Services.AddRazorPages(); // keep if you have Pages/*.cshtml
builder.Services.AddHttpClient(); // required by HealthDetailsController probes

// ---- Options binding ----
builder.Services
    .AddOptions<AlertPlannerOptions>()
    .Bind(builder.Configuration.GetSection("Planner"))
    .ValidateDataAnnotations()
    .ValidateOnStart();

builder.Services
    .AddOptions<SimulationOptions>()
    .Bind(builder.Configuration.GetSection("Simulation"))
    .ValidateOnStart();

builder.Services
    .AddOptions<TestingOptions>()
    .Bind(builder.Configuration.GetSection("Testing"))
    .ValidateOnStart();

// ---- Health probe ----
builder.Services.AddSingleton<LifecycleHealth>();

// ---- DbContext (SQLite) ----
// Testing: separate DB in web project's /data; Dev/Prod: existing behavior.
var isTesting = builder.Environment.IsEnvironment("Testing");

string sqliteConn;
if (isTesting)
{
    var configured = builder.Configuration.GetConnectionString("Default");
    if (!string.IsNullOrWhiteSpace(configured))
    {
        if (configured.Contains("./data") || configured.Contains(@"\data\") || configured.Contains("/data/"))
        {
            var dataDir = Path.Combine(builder.Environment.ContentRootPath, "data");
            Directory.CreateDirectory(dataDir);
        }
        sqliteConn = configured;
    }
    else
    {
        var testDbPath = Path.Combine(builder.Environment.ContentRootPath, "data", "emperizer_test.db");
        Directory.CreateDirectory(Path.GetDirectoryName(testDbPath)!);
        sqliteConn = $"Data Source={testDbPath}";
    }
}
else
{
    sqliteConn = builder.Configuration.GetConnectionString("db")
        ?? "Data Source=emperizer_dev.db";
}

builder.Services.AddDbContext<EmperizerDbContext>(options => options.UseSqlite(sqliteConn));

// ---- Background workers ----
var disableWorkers = builder.Configuration.GetValue<bool>("Testing:DisableWorkers");
if (!disableWorkers)
{
    builder.Services.AddHostedService<AlertLifecycleService>();
    builder.Services.AddHostedService<AutoExitWorker>();
}

// ---- Swagger (dev) ----
builder.Services.AddEndpointsApiExplorer();
builder.Services.AddSwaggerGen();

var app = builder.Build();

// ---- Ensure DB is up to date ----
using (var scope = app.Services.CreateScope())
{
    var db = scope.ServiceProvider.GetRequiredService<EmperizerDbContext>();
    db.Database.Migrate();
}

// ---- HTTP pipeline ----
if (app.Environment.IsDevelopment())
{
    app.UseDeveloperExceptionPage();
    app.UseSwagger();
    app.UseSwaggerUI();
}

// Redirect to HTTPS except during Testing or when EMP_SKIP_HTTPS=1
var skipHttps = Environment.GetEnvironmentVariable("EMP_SKIP_HTTPS") == "1";
if (!app.Environment.IsEnvironment("Testing") && !skipHttps)
{
    app.UseHttpsRedirection();
}

// Static UI
app.UseDefaultFiles();
app.UseStaticFiles();

// APIs and pages
app.MapControllers();
app.MapRazorPages();

// SPA fallback to index.html
app.MapFallbackToFile("index.html");

// ======= STARTUP BANNER + OPEN/CLOSE BROWSERS (robust) =======
var browserProcs = new List<Process>();
Process? watcherProc = null;

string baseUrl = (builder.Configuration["urls"] ?? "http://127.0.0.1:7293")
    .Split(';', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
    .First(u => u.StartsWith("http://", StringComparison.OrdinalIgnoreCase) ||
                u.StartsWith("https://", StringComparison.OrdinalIgnoreCase));

// Create unique, isolated user-data-dir for each window so each is its own process
string tempRoot = Path.Combine(Path.GetTempPath(), "EmperizerEdge");
Directory.CreateDirectory(tempRoot);
string rotatorDir = Path.Combine(tempRoot, "Rotator");
string panelDir = Path.Combine(tempRoot, "ControlPanel");
Directory.CreateDirectory(rotatorDir);
Directory.CreateDirectory(panelDir);

// Start an isolated Edge instance and return its Process
static Process? StartEdgeIsolated(string url, string userDataDir, bool newWindow)
{
    // InPrivate avoids the first-run sync popup; --app gives a clean app window
    var args = $"--user-data-dir=\"{userDataDir}\" --no-first-run --no-default-browser-check --inprivate --app=\"{url}\"";
    if (newWindow) args = $"--new-window {args}";

    try
    {
        return Process.Start(new ProcessStartInfo
        {
            FileName = "msedge.exe",
            Arguments = args,
            UseShellExecute = true    // we just need the PID
        });
    }
    catch { return null; }
}

app.Lifetime.ApplicationStarted.Register(() =>
{
    var urls = string.Join(", ", app.Urls);

    // Banner to console
    Console.WriteLine("=== Emperizer ONLINE ===");
    Console.WriteLine("Environment: " + app.Environment.EnvironmentName);
    Console.WriteLine("Listening on: " + urls);

    // Banner to VS Output → Debug
    app.Logger.LogInformation("=== Emperizer ONLINE ===");
    app.Logger.LogInformation("Environment: {Env}", app.Environment.EnvironmentName);
    app.Logger.LogInformation("Listening on: {Urls}", urls);

    // Open Rotator and ControlPanel as isolated app-windows so PIDs are stable
    var p1 = StartEdgeIsolated($"{baseUrl}/Rotator", rotatorDir, newWindow: true);
    if (p1 != null) browserProcs.Add(p1);

    // slight gap so the second window is reliably separate
    Task.Delay(400).GetAwaiter().GetResult();

    var p2 = StartEdgeIsolated($"{baseUrl}/ControlPanel", panelDir, newWindow: true);
    if (p2 != null) browserProcs.Add(p2);

    // Start a hidden watchdog that will kill these PIDs if THIS process dies (even hard-kill)
    try
    {
        var appPid = Environment.ProcessId;
        var ids = string.Join(",", browserProcs.Where(x => x != null).Select(x => x!.Id));
        var script = $"$pp={appPid}; $ids=@({ids}); while($true){{ try{{ Get-Process -Id $pp -ErrorAction Stop | Out-Null }} catch {{ break }} Start-Sleep -Milliseconds 500 }} foreach($i in $ids){{ try{{ Stop-Process -Id $i -Force -ErrorAction SilentlyContinue }} catch {{}} }}";

        watcherProc = Process.Start(new ProcessStartInfo
        {
            FileName = "powershell",
            Arguments = $"-NoProfile -WindowStyle Hidden -ExecutionPolicy Bypass -Command \"{script}\"",
            UseShellExecute = true
        });
    }
    catch { /* non-fatal */ }

    // --- Startup self-test: resilient ping of /api/health with short retries ---
    System.Threading.Tasks.Task.Run(async () =>
    {
        var attempts = 6;              // total ~10s budget
        var delayMs = 500;            // 0.5s → 1s → 2s → 2s → 2s → 2s

        for (int i = 1; i <= attempts; i++)
        {
            try
            {
                using var hc = new System.Net.Http.HttpClient { Timeout = System.TimeSpan.FromSeconds(2) };
                var r = await hc.GetAsync($"{baseUrl}/api/health");
                app.Logger.LogInformation("Startup self-test /api/health: {Code} (attempt {Attempt}/{Total})",
                    (int)r.StatusCode, i, attempts);
                return; // success; stop retrying
            }
            catch (System.Exception)
            {
                if (i == attempts)
                {
                    app.Logger.LogWarning("Startup self-test failed after {Total} attempts", attempts);
                    return;
                }
                await System.Threading.Tasks.Task.Delay(delayMs);
                delayMs = System.Math.Min(delayMs * 2, 2000); // cap at 2s
            }
        }
    });
});

app.Lifetime.ApplicationStopping.Register(() =>
{
    // Close windows on graceful stop too
    foreach (var p in browserProcs)
    {
        try { if (p != null && !p.HasExited) p.Kill(true); } catch { }
    }
    try { if (watcherProc != null && !watcherProc.HasExited) watcherProc.Kill(true); } catch { }
});
// ======= END OPEN/CLOSE BROWSERS =======

app.Run();

// enable WebApplicationFactory for integration tests
public partial class Program { }
