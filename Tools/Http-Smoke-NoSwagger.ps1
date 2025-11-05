<# 
  Http-Smoke-NoSwagger.ps1
  Minimal HTTP smoke tests for Emperizer (NO Swagger).
  Target: HTTP only, Windows PowerShell 5.1+, default port 7293.

  What it checks (in order):
  1) GET  /api/health
  2) GET  /api/health/summary
  3) POST /api/lifecycle/admin/test/seed-new
  4) POST /api/lifecycle/admin/promote/new-to-tracking
  5) POST /api/lifecycle/tracking/activate
  6) POST /api/lifecycle/admin/exit
  7) GET  /api/lifecycle/admin/recent

  Exit code:
   - 0 on success
   - 1 on any failure

  Usage:
    cd C:\Users\rcic2\source\repos\Emperizer\Tools
    .\Http-Smoke-NoSwagger.ps1
    # or override base url:
    .\Http-Smoke-NoSwagger.ps1 -BaseUrl "http://127.0.0.1:7293"
#>

[CmdletBinding()]
param(
    [string]$BaseUrl = "http://127.0.0.1:7293",
    [int]$TimeoutSec = 15
)

$ErrorActionPreference = "Stop"

function Write-Step($msg) { Write-Host "==> $msg" }
function Pass($msg)      { Write-Host "[PASS] $msg" -ForegroundColor Green }
function Fail($msg)      { Write-Host "[FAIL] $msg" -ForegroundColor Red }

function Invoke-JsonPost {
    param(
        [Parameter(Mandatory=$true)][string]$Url,
        [hashtable]$Body=@{},
        [int]$TimeoutSec = 15
    )
    $json = ($Body | ConvertTo-Json -Depth 10)
    Invoke-WebRequest -UseBasicParsing -Uri $Url -Method Post -ContentType "application/json" -Body $json -TimeoutSec $TimeoutSec
}

# --------- FIXED FUNCTION (PS 5.1 friendly) ---------
function Assert-Status200 {
    param(
        $Resp,                            # accept whatever PS 5.1 returns (BasicHtmlWebResponseObject)
        [Parameter(Mandatory=$true)][string]$Label
    )

    # Try to read StatusCode safely across PS versions
    $code = $null
    if ($null -ne $Resp -and $Resp.PSObject.Properties.Name -contains 'StatusCode') {
        try { $code = [int]$Resp.StatusCode } catch { $code = $null }
    }

    if ($code -eq 200) {
        Pass $Label
        return
    }

    # Build a short preview to help debugging on failure
    $preview = ""
    try {
        if ($Resp -and $Resp.Content) {
            $preview = ($Resp.Content | Out-String).Trim()
        }
    } catch { }

    if ($preview.Length -gt 300) { $preview = $preview.Substring(0,300) + " ..." }

    Fail "$Label (HTTP $code) $preview"
    throw "Non-200"
}
# ----------------------------------------------------

# --------- MAIN FLOW ---------
$failed = $false

try {
    Write-Step "Health: /api/health"
    $r1 = Invoke-WebRequest -UseBasicParsing -Uri "$BaseUrl/api/health" -TimeoutSec $TimeoutSec
    Assert-Status200 -Resp $r1 -Label "GET /api/health"

    Write-Step "Health summary: /api/health/summary"
    $r2 = Invoke-WebRequest -UseBasicParsing -Uri "$BaseUrl/api/health/summary" -TimeoutSec $TimeoutSec
    Assert-Status200 -Resp $r2 -Label "GET /api/health/summary"

    Write-Step "Seed New: POST /api/lifecycle/admin/test/seed-new"
    $r3 = Invoke-JsonPost -Url "$BaseUrl/api/lifecycle/admin/test/seed-new" -Body @{} -TimeoutSec $TimeoutSec
    Assert-Status200 -Resp $r3 -Label "POST /api/lifecycle/admin/test/seed-new"

    Write-Step "Promote New→Tracking: POST /api/lifecycle/admin/promote/new-to-tracking"
    $r4 = Invoke-JsonPost -Url "$BaseUrl/api/lifecycle/admin/promote/new-to-tracking" -Body @{} -TimeoutSec $TimeoutSec
    Assert-Status200 -Resp $r4 -Label "POST /api/lifecycle/admin/promote/new-to-tracking"

    Write-Step "Activate Tracking→Active: POST /api/lifecycle/tracking/activate"
    $r5 = Invoke-JsonPost -Url "$BaseUrl/api/lifecycle/tracking/activate" -Body @{} -TimeoutSec $TimeoutSec
    Assert-Status200 -Resp $r5 -Label "POST /api/lifecycle/tracking/activate"

    Write-Step "Exit: POST /api/lifecycle/admin/exit"
    $r6 = Invoke-JsonPost -Url "$BaseUrl/api/lifecycle/admin/exit" -Body @{} -TimeoutSec $TimeoutSec
    Assert-Status200 -Resp $r6 -Label "POST /api/lifecycle/admin/exit"

    Write-Step "Recent: GET /api/lifecycle/admin/recent"
    $r7 = Invoke-WebRequest -UseBasicParsing -Uri "$BaseUrl/api/lifecycle/admin/recent" -TimeoutSec $TimeoutSec
    Assert-Status200 -Resp $r7 -Label "GET /api/lifecycle/admin/recent"

    Write-Host ""
    Pass "HTTP SMOKE COMPLETE"
}
catch {
    $failed = $true
    Write-Host ""
    Fail "HTTP SMOKE FAILED: $($_.Exception.Message)"
}
finally {
    if ($failed) { exit 1 } else { exit 0 }
}
