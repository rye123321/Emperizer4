# Smoke-Lifecycle-Debug.ps1  — PS 5.1, HTTP only, Testing env (:7293)
# Auto-finds newest New alert, probes price-gate direction, then activates, exits, closes.

$ErrorActionPreference = "Stop"
$base = "http://127.0.0.1:7293"

function JPOST($path, $obj) {
  $json = $obj | ConvertTo-Json -Depth 8
  try {
    Invoke-WebRequest -UseBasicParsing -TimeoutSec 10 -Method POST -ContentType "application/json" -Body $json -Uri ($base + $path)
  } catch {
    # Try to read server error body if present
    $body = ""
    try { $reader = New-Object IO.StreamReader($_.Exception.Response.GetResponseStream()); $body = $reader.ReadToEnd() } catch {}
    throw "POST $path -> $($_.Exception.Message)`n$body"
  }
}

Write-Host "== Health ==" -ForegroundColor Cyan
(Invoke-WebRequest -UseBasicParsing "$base/api/health/version").StatusCode | Out-Null
(Invoke-WebRequest -UseBasicParsing "$base/api/health/summary").StatusCode | Out-Null
Write-Host "Health OK" -ForegroundColor Green

Write-Host "`n== Pull newest New alert ==" -ForegroundColor Cyan
$alertsJson = (Invoke-WebRequest -UseBasicParsing "$base/api/alerts").Content
$alerts = $alertsJson | ConvertFrom-Json

# Prefer EUR_USD + New; else any New; else bail.
$cand = $alerts | Where-Object { $_.state -eq "New" -and $_.symbol -eq "EUR_USD" } |
        Sort-Object createdAt -Descending | Select-Object -First 1
if (-not $cand) {
  $cand = $alerts | Where-Object { $_.state -eq "New" } |
          Sort-Object createdAt -Descending | Select-Object -First 1
}
if (-not $cand) { throw "No alert in state=New found. Seed one, then rerun." }

$id  = [int]$cand.id
$ap  = [decimal]$cand.alertPrice
$dir = "$($cand.direction)"  # e.g., "Long","Short" or "Buy","Sell"
if ($dir -eq "Buy")  { $dir = "Long"  }
if ($dir -eq "Sell") { $dir = "Short" }

Write-Host ("Using alert id={0}, symbol={1}, direction={2}, alertPrice={3}" -f $id,$cand.symbol,$dir,$ap) -ForegroundColor Yellow

# Helper: build three probe cases relative to alertPrice, respecting side.
# We’ll test both sides in case internal gate expects opposite relation.
$step = 0.00030

function ProbeNewToTracking($label, $bid, $ask) {
  $payload = @{ id = $id; bid = [decimal]$bid; ask = [decimal]$ask }
  try {
    $r = JPOST "/api/lifecycle/admin/promote/new-to-tracking" $payload
    Write-Host ("{0} -> {1}" -f $label, $r.StatusCode) -ForegroundColor Green
    return $true
  } catch {
    Write-Host ("{0} -> FAIL`n{1}" -f $label, $_) -ForegroundColor Red
    return $false
  }
}

Write-Host "`n== Probe NEW -> TRACKING gate ==" -ForegroundColor Cyan
# Case A: Ask ABOVE alert a bit
$okA = ProbeNewToTracking "A (Ask above)" ($ap - $step) ($ap + $step)
# Case B: Ask BELOW alert a bit
$okB = $false; if (-not $okA) { $okB = ProbeNewToTracking "B (Ask below)" ($ap - (2*$step)) ($ap - $step) }
# Case C: Ask EQUAL
$okC = $false; if (-not ($okA -or $okB)) { $okC = ProbeNewToTracking "C (Ask equal)" ($ap - $step) ($ap + 0.00000) }

if (-not ($okA -or $okB -or $okC)) {
  throw "Could not promote NEW -> TRACKING. See failures above (server returned 4xx/5xx)."
}

# Decide winning direction for the next step
$useAbove = $okA
$useBelow = $okB -and (-not $okA)

Write-Host "`n== Promote TRACKING -> ACTIVE ==" -ForegroundColor Cyan
if ($useAbove) {
  # push a little further above
  $p2 = @{ id = $id; bid = [decimal]($ap - (2*$step)); ask = [decimal]($ap + (2*$step)) }
} elseif ($useBelow) {
  # push a little further below
  $p2 = @{ id = $id; bid = [decimal]($ap - (3*$step)); ask = [decimal]($ap - (2*$step)) }
} else {
  # equal case — nudge above by default
  $p2 = @{ id = $id; bid = [decimal]($ap - (2*$step)); ask = [decimal]($ap + (1*$step)) }
}

$r2 = JPOST "/api/lifecycle/admin/promote/tracking-to-active" $p2
Write-Host ("TRACKING -> ACTIVE -> {0}" -f $r2.StatusCode) -ForegroundColor Green

Write-Host "`n== Exit and Close ==" -ForegroundColor Cyan
# Choose exit direction consistent with prior nudge
if ($useBelow) {
  # price moved down to pass gate; exit slightly lower
  $exitPx = [decimal]($ap - (4*$step))
} else {
  # above/equal path; exit slightly higher
  $exitPx = [decimal]($ap + (4*$step))
}
$r3 = JPOST "/api/lifecycle/admin/exit"  @{ id = $id; exitPrice = $exitPx; reason = "debug-smoke" }
Write-Host ("Exit -> {0}" -f $r3.StatusCode) -ForegroundColor Green

$r4 = JPOST "/api/lifecycle/admin/close" @{ id = $id }
Write-Host ("Close -> {0}" -f $r4.StatusCode) -ForegroundColor Green

Write-Host "`nSUCCESS: id=$id  New -> Tracking -> Active -> Exit -> Close" -ForegroundColor Green
