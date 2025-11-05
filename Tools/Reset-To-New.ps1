<# Reset-To-New.ps1
   Ensures the system ends with exactly ONE fresh NEW record.
   Steps:
     - If any Tracking exists -> activate it
     - If any Active exists   -> exit it
     - Seed a NEW if none exists
     - Print a compact table
#>

[CmdletBinding()]
param(
  [string]$BaseUrl = "http://127.0.0.1:7293",
  [int]$TimeoutSec = 15
)

$ErrorActionPreference = "Stop"

function Get-Json($url) {
  (Invoke-WebRequest -UseBasicParsing -Uri $url -TimeoutSec $TimeoutSec).Content | ConvertFrom-Json
}
function Post-Json($url, $body) {
  $json = ($body | ConvertTo-Json -Depth 10)
  Invoke-WebRequest -UseBasicParsing -Uri $url -Method Post -ContentType "application/json" -Body $json -TimeoutSec $TimeoutSec
}

Write-Host "==> Reset-to-NEW starting"

# 1) Finish any Tracking -> Active
$recent = Get-Json "$BaseUrl/api/lifecycle/admin/recent"
$trk = ($recent.items | Where-Object state -eq "Tracking" | Sort-Object createdAt -Descending | Select-Object -First 1)
if ($trk) {
  Post-Json "$BaseUrl/api/lifecycle/tracking/activate" @{ id = $trk.id } | Out-Null
  Write-Host "[OK] Activated Tracking id=$($trk.id)"
}

# 2) Exit any Active -> Exited
$recent = Get-Json "$BaseUrl/api/lifecycle/admin/recent"
$act = ($recent.items | Where-Object state -eq "Active" | Sort-Object createdAt -Descending | Select-Object -First 1)
if ($act) {
  Post-Json "$BaseUrl/api/lifecycle/admin/exit" @{ id = $act.id } | Out-Null
  Write-Host "[OK] Exited Active id=$($act.id)"
}

# 3) Ensure one NEW
$recent = Get-Json "$BaseUrl/api/lifecycle/admin/recent"
$new = ($recent.items | Where-Object state -eq "New" | Sort-Object createdAt -Descending | Select-Object -First 1)
if (-not $new) {
  Post-Json "$BaseUrl/api/lifecycle/admin/test/seed-new" @{} | Out-Null
  $recent = Get-Json "$BaseUrl/api/lifecycle/admin/recent"
  $new = ($recent.items | Where-Object state -eq "New" | Sort-Object createdAt -Descending | Select-Object -First 1)
  Write-Host "[OK] Seeded NEW id=$($new.id)"
} else {
  Write-Host "[OK] NEW already present id=$($new.id)"
}

# 4) Show compact table
$recent.items |
  Select-Object id,symbol,state,createdAt |
  Sort-Object createdAt -Descending |
  Format-Table -Auto

Write-Host "==> Reset-to-NEW complete"
