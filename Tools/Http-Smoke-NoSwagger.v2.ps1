<# 
  Http-Smoke-NoSwagger.v2.ps1
  Id-aware, idempotent HTTP smoke for Emperizer (NO Swagger).
  - Windows PowerShell 5.1+ compatible
  - HTTP only (default http://127.0.0.1:7293)
  - Handles "already in state" gracefully (NOOP PASS)
  - Always supplies { id } when required by endpoints

  Sequence:
    0) Health checks
    1) If Tracking exists -> activate it (Tracking -> Active) [NOOP if none]
    2) If Active exists   -> exit it    (Active   -> Exited) [NOOP if none]
    3) Ensure at least one New exists (seed if needed)
    4) Promote newest New -> Tracking
    5) Summary + proper exit code

  Exit codes:
    0 = success / noops OK
    1 = failure
#>

[CmdletBinding()]
param(
  [string]$BaseUrl    = "http://127.0.0.1:7293",
  [int]   $TimeoutSec = 15
)

$ErrorActionPreference = "Stop"

function Write-Step($m) { Write-Host "==> $m" }
function Pass($m)      { Write-Host "[PASS] $m" -ForegroundColor Green }
function Info($m)      { Write-Host "[INFO] $m" -ForegroundColor Cyan }
function Warn($m)      { Write-Host "[NOOP] $m" -ForegroundColor DarkYellow }
function Fail($m)      { Write-Host "[FAIL] $m" -ForegroundColor Red }

function Get-Json($url) {
  (Invoke-WebRequest -UseBasicParsing -Uri $url -TimeoutSec $TimeoutSec).Content | ConvertFrom-Json
}

function Post-Json($url, $body) {
  $json = ($body | ConvertTo-Json -Depth 10)
  Invoke-WebRequest -UseBasicParsing -Uri $url -Method Post -ContentType "application/json" -Body $json -TimeoutSec $TimeoutSec
}

function Try-Post {
  param([string]$Url,[hashtable]$Body,[string]$Label)

  try {
    $resp = Post-Json $Url $Body
    if ($resp.StatusCode -eq 200) { Pass $Label; return @{ ok=$true; status=200; body=$resp.Content } }
    Fail "$Label (HTTP $($resp.StatusCode))"; return @{ ok=$false; status=$resp.StatusCode; body=$resp.Content }
  } catch {
    $resp = $_.Exception.Response
    if ($resp) {
      $sr = New-Object IO.StreamReader($resp.GetResponseStream()); $b = $sr.ReadToEnd(); $sr.Close()
      Warn "$Label -> HTTP $($resp.StatusCode.value__)  $b"
      return @{ ok=$false; status=[int]$resp.StatusCode.value__; body=$b }
    } else {
      Fail "$Label -> $($_.Exception.Message)"; return @{ ok=$false; status=-1; body=$_.Exception.Message }
    }
  }
}

function Summary {
  $det = Get-Json "$BaseUrl/api/health/details?probeDb=1"
  $rec = Get-Json "$BaseUrl/api/lifecycle/admin/recent"
  Write-Host ""
  Info ("Summary: instruments={0} alerts={1}" -f $det.db.instrumentCount, $det.db.alertCount)
  $rec.items |
    Select-Object id,symbol,state,createdAt |
    Sort-Object createdAt -Descending |
    Format-Table -Auto
  Write-Host ""
}

# ---- MAIN ----
$failed = $false

try {
  # 0) Health
  Write-Step "Health"
  (Invoke-WebRequest -UseBasicParsing "$BaseUrl/api/health"         -TimeoutSec $TimeoutSec) | Out-Null;  Pass "GET /api/health"
  (Invoke-WebRequest -UseBasicParsing "$BaseUrl/api/health/summary" -TimeoutSec $TimeoutSec) | Out-Null;  Pass "GET /api/health/summary"

  # Pull current states
  $recent = Get-Json "$BaseUrl/api/lifecycle/admin/recent"
  $latestTracking = ($recent.items | Where-Object state -eq "Tracking" | Sort-Object createdAt -Descending | Select-Object -First 1)
  $latestActive   = ($recent.items | Where-Object state -eq "Active"   | Sort-Object createdAt -Descending | Select-Object -First 1)

  # 1) If Tracking exists -> activate
  Write-Step "Activate Tracking -> Active (if any)"
  if ($null -ne $latestTracking) {
    $res = Try-Post -Url "$BaseUrl/api/lifecycle/tracking/activate" -Body @{ id = $latestTracking.id } -Label "POST /api/lifecycle/tracking/activate (id=$($latestTracking.id))"
    if (-not $res.ok -and $res.status -ne 409 -and $res.status -ne 400) { throw "activate failed" }
  } else {
    Warn "No Tracking item found (noop)"
  }

  # 2) If Active exists -> exit
  Write-Step "Exit Active -> Exited (if any)"
  # refresh recent after potential activation
  $recent = Get-Json "$BaseUrl/api/lifecycle/admin/recent"
  $latestActive = ($recent.items | Where-Object state -eq "Active" | Sort-Object createdAt -Descending | Select-Object -First 1)
  if ($null -ne $latestActive) {
    $res = Try-Post -Url "$BaseUrl/api/lifecycle/admin/exit" -Body @{ id = $latestActive.id } -Label "POST /api/lifecycle/admin/exit (id=$($latestActive.id))"
    if (-not $res.ok -and $res.status -ne 409 -and $res.status -ne 400) { throw "exit failed" }
  } else {
    Warn "No Active item found (noop)"
  }

  # 3) Ensure at least one New exists (seed if needed)
  Write-Step "Ensure one NEW exists (seed if none)"
  $recent = Get-Json "$BaseUrl/api/lifecycle/admin/recent"
  $newItem = ($recent.items | Where-Object state -eq "New" | Sort-Object createdAt -Descending | Select-Object -First 1)
  if ($null -eq $newItem) {
    $res = Try-Post -Url "$BaseUrl/api/lifecycle/admin/test/seed-new" -Body @{} -Label "POST /api/lifecycle/admin/test/seed-new"
    if (-not $res.ok) { throw "seed failed" }
    $recent = Get-Json "$BaseUrl/api/lifecycle/admin/recent"
    $newItem = ($recent.items | Where-Object state -eq "New" | Sort-Object createdAt -Descending | Select-Object -First 1)
  } else {
    Warn ("Already have NEW (id={0})" -f $newItem.id)
  }

  # 4) Promote newest NEW -> Tracking (id required)
  Write-Step "Promote NEW -> Tracking"
  if ($null -ne $newItem) {
    $res = Try-Post -Url "$BaseUrl/api/lifecycle/admin/promote/new-to-tracking" -Body @{ id = $newItem.id } -Label "POST /api/lifecycle/admin/promote/new-to-tracking (id=$($newItem.id))"
    if (-not $res.ok -and $res.status -ne 409 -and $res.status -ne 400) { throw "promote failed" }
  } else {
    Warn "No NEW item to promote (noop)"
  }

  Summary
  Pass "HTTP SMOKE v2 COMPLETE"
}
catch {
  $failed = $true
  Write-Host ""
  Fail "HTTP SMOKE v2 FAILED: $($_.Exception.Message)"
}
finally {
  if ($failed) { exit 1 } else { exit 0 }
}
