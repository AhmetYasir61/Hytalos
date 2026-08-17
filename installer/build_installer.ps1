# Builds FWEditorSetup.exe end to end.
#
#   powershell -ExecutionPolicy Bypass -File installer\build_installer.ps1
#
# Steps: export the Unity package -> fetch Unity Hub (optional) -> compile with Inno Setup.
# Everything it depends on is free: Unity Personal, Inno Setup, Unity Hub.

param(
  [string]$UnityPath = "",
  [string]$ProjectPath = (Resolve-Path "$PSScriptRoot\.."),
  [switch]$SkipUnityExport,
  [switch]$SkipHubDownload
)

$ErrorActionPreference = "Stop"

function Find-Unity {
  if ($UnityPath -and (Test-Path $UnityPath)) { return $UnityPath }

  # Newest installed editor wins — the project pins its version in ProjectVersion.txt,
  # but any 6000.x editor can run the export.
  $roots = @(
    "$env:ProgramFiles\Unity\Hub\Editor",
    "$env:LOCALAPPDATA\Programs\Unity\Hub\Editor"
  ) | Where-Object { Test-Path $_ }

  foreach ($root in $roots) {
    $candidate = Get-ChildItem $root -Directory |
      Sort-Object Name -Descending |
      ForEach-Object { Join-Path $_.FullName "Editor\Unity.exe" } |
      Where-Object { Test-Path $_ } |
      Select-Object -First 1
    if ($candidate) { return $candidate }
  }

  throw "Unity editor not found. Pass -UnityPath 'C:\...\Unity.exe'."
}

function Find-InnoSetup {
  $candidates = @(
    "${env:ProgramFiles(x86)}\Inno Setup 6\ISCC.exe",
    "$env:ProgramFiles\Inno Setup 6\ISCC.exe"
  )
  foreach ($c in $candidates) { if (Test-Path $c) { return $c } }
  throw "Inno Setup 6 not found. Install it free from https://jrsoftware.org/isdl.php"
}

# ---------------------------------------------------------------- 1. Unity export

if (-not $SkipUnityExport) {
  $unity = Find-Unity
  Write-Host "[1/3] Exporting FWEditor package with $unity"

  $logFile = Join-Path $PSScriptRoot "unity-export.log"

  & $unity -quit -batchmode -nographics `
    -projectPath $ProjectPath `
    -executeMethod FireWing.EditorTools.FWBuildPipeline.ExportEditorPackage `
    -logFile $logFile

  if ($LASTEXITCODE -ne 0) {
    Write-Host "Unity export failed. Last 40 log lines:" -ForegroundColor Red
    Get-Content $logFile -Tail 40
    throw "Unity exited with code $LASTEXITCODE"
  }
} else {
  Write-Host "[1/3] Skipping Unity export (-SkipUnityExport)"
}

$package = Join-Path $ProjectPath "Build\FWEditor\FWEditor.unitypackage"
if (-not (Test-Path $package)) {
  throw "Expected $package but it does not exist. Run without -SkipUnityExport."
}

# ------------------------------------------------------------- 2. Unity Hub bundle

$hubSetup = Join-Path $PSScriptRoot "UnityHubSetup.exe"
if (-not $SkipHubDownload -and -not (Test-Path $hubSetup)) {
  Write-Host "[2/3] Downloading Unity Hub bootstrapper"
  try {
    Invoke-WebRequest -Uri "https://public-cdn.cloud.unity3d.com/hub/prod/UnityHubSetup.exe" `
      -OutFile $hubSetup -UseBasicParsing
  } catch {
    # A missing Hub bundle only downgrades the installer, it does not break it —
    # the [Files] entry is gated behind the unityhub task and a Check.
    Write-Warning "Could not download Unity Hub: $_"
    Write-Warning "The installer will be built without the bundled Hub."
  }
} else {
  Write-Host "[2/3] Unity Hub bootstrapper already present or skipped"
}

# ----------------------------------------------------------------- 3. Inno Setup

$iscc = Find-InnoSetup
Write-Host "[3/3] Compiling installer with $iscc"

& $iscc (Join-Path $PSScriptRoot "FWEditor.iss")
if ($LASTEXITCODE -ne 0) { throw "Inno Setup failed with code $LASTEXITCODE" }

$output = Join-Path $PSScriptRoot "Output\FWEditorSetup.exe"
Write-Host ""
Write-Host "Done: $output" -ForegroundColor Green
Write-Host "Upload it to the site as /dl/FWEditorSetup.exe"
