# Tests-Battery.ps1 — HTTP-only lifecycle discovery & smoke tests (PowerShell 5.1)

$ErrorActionPreference = "Stop"
$base = "http://127.0.0.1:7293"

function JGET($url) {
  try {
    $r = Invoke-WebRequest -UseBasicParsing -TimeoutSec 8 -Uri $url
    if ($r.StatusCode -ne 200) { Write-Warning "GET $url -> $($r.StatusCode)"; return $null }
    return $r.Content
  } catch { Write-Warning "GET $url -> $($_.Exception.Message)"; return $null }
}

function JREQ($method, $url, $bodyObj=$null) {
  try {
    if ($null -ne $bodyObj) {
      $body = ($bodyObj | ConvertTo-Json -Depth 6)
      $r = Invoke-WebRequest -UseBasicParsing -TimeoutSec 8 -Method $method -ContentType "application/json" -Body $body -Uri $url
    } else {
      $r = Invoke-WebRequest -UseBasicParsing -TimeoutSec 8 -Method $method -Uri $url
    }
    [pscustomobject]@{ Method=$method; Url=$url; Status=$r.StatusCode; Content=$r.Content }
  } catch {
    [pscustomobject]@{ Method=$method; Url=$url; Status="ERR"; Content=$_.Exception.Message }
  }
}

Write-Host "== Health checks ==" -ForegroundColor Cyan
JGET "$base/api/health/version"                 | Out-String | Write-Host
JGET "$base/api/health/summary"                 | Out-String | Write-Host
JGET "$base/api/health/details?probeDb=1"       | Out-String | Write-Host
JGET "$base/api/instruments"                    | Out-String | Write-Host
JGET "$base/api/alerts"                         | Out-String | Write-Host

Write-Host "`n== Try Swagger (if available) ==" -ForegroundColor Cyan
$swagger = JGET "$base/swagger/v1/swagger.json"
if ($swagger) {
  Write-Host "Swagger present. Listing any 'lifecycle' paths:" -ForegroundColor Green
  ($swagger | ConvertFrom-Json).paths.psobject.Properties.Name |
    Where-Object { $_ -match "lifecycle" } | ForEach-Object { "  - $_" } | Write-Host
} else {
  Write-Host "No swagger reachable; will probe routes." -ForegroundColor Yellow
}

# ----- Probe likely Lifecycle routes -----
$pair   = "EUR_USD"
$side   = "long"
$alert  = 1.07500
$target = 1.07800

$seedBases     = @(
  "/api/lifecycle/new/seed",
  "/api/lifecycle/seed",
  "/api/lifecycleadmin/seed",
  "/api/admin/seed",
  "/api/lifecycle/new/create"
)
$promoteBases  = @(
  "/api/lifecycle/tracking/promote",
  "/api/lifecycle/tracking/promoteToTracking",
  "/api/lifecycle/promote/tracking",
  "/api/lifecycleadmin/promote/tracking"
)
$activateBases = @(
  "/api/lifecycle/tracking/activate",
  "/api/lifecycle/activate",
  "/api/lifecycleadmin/activate"
)
$exitBases     = @(
  "/api/lifecycle/exit/close",
  "/api/lifecycle/exit",
  "/api/lifecycleadmin/exit/close"
)

Write-Host "`n== Probing SEED ==" -ForegroundColor Cyan
$seedResult = $null
foreach ($p in $seedBases) {
  $r = JREQ "POST" "$base$p" @{ pair=$pair; side=$side; alert=$alert; target=$target }
  "{0} {1} -> {2}" -f $r.Method, $r.Url, $r.Status | Write-Host
  if ($r.Status -eq 200 -or $r.Status -eq 201) { $seedResult = $r; break }

  $qs = "$base$p?pair=$pair&side=$side&alert=$alert&target=$target"
  $r2 = JREQ "GET" $qs
  "{0} {1} -> {2}" -f $r2.Method, $r2.Url, $r2.Status | Write-Host
  if ($r2.Status -eq 200 -or $r2.Status -eq 201) { $seedResult = $r2; break }
}
if (-not $seedResult) { Write-Host "No working SEED route found." -ForegroundColor Red; return }

$id = ($seedResult.Content | Select-String -Pattern '"id"\s*:\s*(\d+)' -AllMatches).Matches.Value |
      ForEach-Object { ($_ -replace '[^\d]','') } | Select-Object -First 1
if (-not $id) { Write-Host "Could not parse id from seed response:" -ForegroundColor Red; $seedResult.Content | Write-Host; return }
Write-Host ("Seeded id = {0}" -f $id) -ForegroundColor Green

Write-Host "`n== Probing PROMOTE to Tracking ==" -ForegroundColor Cyan
$promoteOK = $false
foreach ($p in $promoteBases) {
  $r = JREQ "POST" "$base$p?id=$id"
  "{0} {1} -> {2}" -f $r.Method, $r.Url, $r.Status | Write-Host
  if ($r.Status -eq 200 -or $r.Status -eq 204) { $promoteOK = $true; break }

  $r2 = JREQ "GET" "$base$p?id=$id"
  "{0} {1} -> {2}" -f $r2.Method, $r2.Url, $r2.Status | Write-Host
  if ($r2.Status -eq 200 -or $r2.Status -eq 204) { $promoteOK = $true; break }
}
if (-not $promoteOK) { Write-Host "No working PROMOTE route found." -ForegroundColor Red; return }

Write-Host "`n== Probing ACTIVATE (Tracking -> Active) ==" -ForegroundColor Cyan
$activateOK = $false
foreach ($p in $activateBases) {
  $r = JREQ "POST" "$base$p?id=$id"
  "{0} {1} -> {2}" -f $r.Method, $r.Url, $r.Status | Write-Host
  if ($r.Status -eq 200 -or $r.Status -eq 204) { $activateOK = $true; break }

  $r2 = JREQ "GET" "$base$p?id=$id"
  "{0} {1} -> {2}" -f $r2.Method, $r2.Url, $r2.Status | Write-Host
  if ($r2.Status -eq 200 -or $r2.Status -eq 204) { $activateOK = $true; break }
}
if (-not $activateOK) { Write-Host "No working ACTIVATE route found." -ForegroundColor Red; return }

Write-Host "`n== Probing EXIT/CLOSE ==" -ForegroundColor Cyan
$exitOK = $false
foreach ($p in $exitBases) {
  $r = JREQ "POST" "$base$p?id=$id"
  "{0} {1} -> {2}" -f $r.Method, $r.Url, $r.Status | Write-Host
  if ($r.Status -eq 200 -or $r.Status -eq 204) { $exitOK = $true; break }

  $r2 = JREQ "GET" "$base$p?id=$id"
  "{0} {1} -> {2}" -f $r2.Method, $r2.Url, $r2.Status | Write-Host
  if ($r2.Status -eq 200 -or $r2.Status -eq 204) { $exitOK = $true; break }
}
if (-not $exitOK) { Write-Host "No working EXIT route found." -ForegroundColor Red; return }

Write-Host "`n== SUCCESS: lifecycle seed -> promote -> activate -> exit completed ==" -ForegroundColor Green
