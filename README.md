# Emperizer — Quick Run & Verify

**Host/Port:** `http://127.0.0.1:7293` (HTTP only)

## Daily Run (Development or Testing)
1. Open the solution in Visual Studio.
2. Select the **Development** or **Testing** profile.
   - `Testing` uses `appsettings.Testing.json` and disables workers.
3. Run (F5).

## What you should see
- **Console & VS Output → Debug** show the startup banner (env + URLs).
- Two Edge windows open: **Rotator** and **ControlPanel**.
- One-time log line after startup:
