# Smoke-Lifecycle.ps1 — HTTP-only golden lifecycle test (Testing env)
# Runs: seed -> promote(new->tracking) -> promote(tracking->active) -> exit -> close

$ErrorActionPreference = "Stop"
$base = "http://127.0.0.1:7293"

function PostJson($path, $obj) {
  $json = $obj | ConvertTo-Json -Depth 6
  Invoke-WebRequest -UseBasicParsing -TimeoutSec 10 -Method POST -ContentType "application/json" -Body $json -Uri ($base + $path)
}

# --- 0) Health sanity ---
Invoke-WebRequest -UseBasicParsing "$base/api/health/version"  | Out-Null
Invoke-WebRequest -UseBasicParsing "$base/api/health/summary"  | Out-Null
Write-Host "Health OK" -ForegroundColor Green

# Pick a clean seed close to EUR_USD numbers
$seed = @{
  symbol      = "EUR_USD"
  direction   = "Long"        # Long | Short
  alertPrice  = 1.07500
}
$r = PostJson "/api/lifecycle/admin/test/seed-new" $seed
$r.StatusCode | Out-Null
$content = $r.Content
$id = ($content | Select-String -Pattern '"id"\s*:\s*(\d+)' -AllMatches).Matches.Value `
      | ForEach-Object { ($_ -replace '[^\d]','') } | Select-Object -First 1
if (-not $id) { throw "Could not parse id from seed response: $content" }
Write-Host "Seeded id=$id" -ForegroundColor Green

# For Long, we need Ask >= AlertPrice for price gate.
$ap = [decimal]$seed.alertPrice
$step = 0.00030
$promote1 = @{ id = [int]$id; bid = $ap - $step; ask = $ap + $step }
$r1 = PostJson "/api/lifecycle/admin/promote/new-to-tracking" $promote1
if ($r1.StatusCode -notin 200,204) { throw "Promote NEW->TRACKING failed: $($r1.StatusCode) $($r1.Content)" }
Write-Host "Promoted NEW -> TRACKING" -ForegroundColor Green

# Push it a little further to satisfy the second gate.
$promote2 = @{ id = [int]$id; bid = $ap - (2*$step); ask = $ap + (2*$step) }
$r2 = PostJson "/api/lifecycle/admin/promote/tracking-to-active" $promote2
if ($r2.StatusCode -notin 200,204) { throw "Promote TRACKING->ACTIVE failed: $($r2.StatusCode) $($r2.Content)" }
Write-Host "Promoted TRACKING -> ACTIVE" -ForegroundColor Green

# Exit at a price (for the test, nudge above alert)
$exit = @{ id = [int]$id; exitPrice = $ap + (3*$step); reason = "smoke-exit" }
$r3 = PostJson "/api/lifecycle/admin/exit" $exit
if ($r3.StatusCode -notin 200,204) { throw "Exit failed: $($r3.StatusCode) $($r3.Content)" }
Write-Host "Exit recorded" -ForegroundColor Green

# Close the alert
$close = @{ id = [int]$id }
$r4 = PostJson "/api/lifecycle/admin/close" $close
if ($r4.StatusCode -notin 200,204) { throw "Close failed: $($r4.StatusCode) $($r4.Content)" }
Write-Host "Closed" -ForegroundColor Green

Write-Host "SUCCESS: seed -> tracking -> active -> exit -> close" -ForegroundColor Green
