<#  New-Snapshot.ps1  (PS5-safe + auto-find Git.exe incl. Visual Studio)
    Creates a unique, time-stamped branch from current files, commits (if needed),
    pushes to origin, and prints the new branch name.
#>

param([string]$Note = "")
$ErrorActionPreference = 'Stop'

function Resolve-GitExe {
  # 1) Try PATH
  try {
    $cmd = Get-Command git -ErrorAction Stop
    if ($cmd -and $cmd.Source) { return $cmd.Source }
    if ($cmd -and $cmd.Path)   { return $cmd.Path }
  } catch { }

  # 2) Common Git for Windows locations
  $common = @(
    "$env:ProgramFiles\Git\cmd\git.exe",
    "$env:ProgramFiles\Git\bin\git.exe",
    "$env:LocalAppData\Programs\Git\cmd\git.exe",
    "C:\Program Files\Git\cmd\git.exe",
    "C:\Program Files\Git\bin\git.exe"
  )
  foreach ($p in $common) { if (Test-Path $p) { return $p } }

  # 3) Visual Studio 2022 bundled Git (Community/Professional/Enterprise)
  $vsRoots = @(
    "$env:ProgramFiles\Microsoft Visual Studio\2022",
    "$env:ProgramFiles(x86)\Microsoft Visual Studio\2022"
  ) | Where-Object { $_ -and (Test-Path $_) }

  foreach ($root in $vsRoots) {
    $candidates = @(
      "$root\*\Common7\IDE\CommonExtensions\Microsoft\TeamFoundation\Git\cmd\git.exe",
      "$root\*\Common7\IDE\CommonExtensions\Microsoft\TeamFoundation\Team Explorer\Git\cmd\git.exe"
    )
    foreach ($glob in $candidates) {
      $found = Get-Item -LiteralPath $glob -ErrorAction SilentlyContinue
      if (-not $found) { $found = Get-ChildItem -Path $root -Filter git.exe -Recurse -ErrorAction SilentlyContinue | Where-Object { $_.FullName -like "*\Git\cmd\git.exe" } | Select-Object -First 1 }
      if ($found) { return $found.FullName }
    }
  }

  throw "Git.exe not found. Install Git for Windows (https://git-scm.com/download/win) or add Git to PATH."
}

$GIT = Resolve-GitExe
Set-Alias -Name git -Value $GIT -Scope Script

function Assert-InGitRepo {
  if (-not (Test-Path ".git")) {
    throw "This folder is not a Git repository ('.git' missing). Run from the repo root (where Emperizer.sln lives)."
  }
}

function Ensure-GitIdentity {
  $n = ""; $e = ""
  try { $n = git config user.name 2>$null } catch {}
  try { $e = git config user.email 2>$null } catch {}
  if (-not $n) { git config user.name  "rye123321" | Out-Null }
  if (-not $e) { git config user.email "you@example.com" | Out-Null }
}

Assert-InGitRepo
Ensure-GitIdentity

# Timestamped branch name (UTC)
$tsUtc = (Get-Date).ToUniversalTime().ToString("yyyy-MM-dd-HHmmss")
$short = (git rev-parse --short HEAD)
$slug  = ($Note -replace '[^a-zA-Z0-9\-]+','-').Trim('-')
if ($slug) { $slug = "$slug-" }
$branch = "snap/$tsUtc-${slug}$short"

Write-Host "==> Using Git at: $GIT"
Write-Host "==> New snapshot branch: $branch"

git add -A
$pending = git status --porcelain
if ($pending) {
  $msg = ("Snapshot: {0} {1}" -f $tsUtc, $Note).Trim()
  git commit -m "$msg"
} else {
  Write-Host "No local changes to commit; snapshot will point at current HEAD."
}

git switch -c "$branch"
git push -u origin "$branch"

Write-Host "`n✅ Snapshot complete."
Write-Host "   Newest branch on GitHub: $branch"
