<# CI-Smoke.ps1
   Thin wrapper so local/CI can run a single command for smoke.
   - Uses HTTP only, default http://127.0.0.1:7293
   - Returns the same exit code as Http-Smoke-NoSwagger.v2.ps1
#>

[CmdletBinding()]
param(
  [string]$BaseUrl = "http://127.0.0.1:7293",
  [int]$TimeoutSec = 15
)

$ErrorActionPreference = "Stop"

$here = Split-Path -Parent $MyInvocation.MyCommand.Path
$smoke = Join-Path $here "Http-Smoke-NoSwagger.v2.ps1"

if (-not (Test-Path $smoke)) {
  Write-Host "[FAIL] Could not find $smoke" -ForegroundColor Red
  exit 2
}

# Build the args list safely
$argList = @()
$argList += "-BaseUrl";    $argList += $BaseUrl
$argList += "-TimeoutSec"; $argList += $TimeoutSec

# Invoke and bubble up exit code
& powershell -NoProfile -ExecutionPolicy Bypass -File $smoke @argList
exit $LASTEXITCODE
