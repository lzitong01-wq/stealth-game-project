#Requires -Version 5.1
<#
.SYNOPSIS
  Build this Unity project to WebGL under ./dist for Zaohua Game Builder preview/upload.
.NOTES
  Override editor with $env:UNITY_EDITOR_PATH if needed.
  Unity.exe may return before the Editor child exits; we poll dist + build log.
#>
$ErrorActionPreference = 'Stop'
$ProjectRoot = $PSScriptRoot
$Dist = Join-Path $ProjectRoot 'dist'
$LogDir = Join-Path $ProjectRoot 'Logs'
$BuildLog = Join-Path $LogDir 'webgl-build.log'
$Method = 'StealthPrototype.Editor.WebGLBuilder.BuildWebGL'
$MaxAttempts = 3
$BuildTimeoutSec = 900

function Find-UnityEditor {
  if ($env:UNITY_EDITOR_PATH -and (Test-Path $env:UNITY_EDITOR_PATH)) {
    return (Resolve-Path $env:UNITY_EDITOR_PATH).Path
  }

  $versionFile = Join-Path $ProjectRoot 'ProjectSettings\ProjectVersion.txt'
  $wanted = $null
  if (Test-Path $versionFile) {
    $line = Get-Content $versionFile | Where-Object { $_ -match 'm_EditorVersion:' } | Select-Object -First 1
    if ($line -match 'm_EditorVersion:\s*(.+)$') { $wanted = $Matches[1].Trim() }
  }

  $candidates = @()
  foreach ($root in @(
      'D:\unity',
      "$env:ProgramFiles\Unity\Hub\Editor",
      "${env:ProgramFiles(x86)}\Unity\Hub\Editor",
      "$env:LOCALAPPDATA\Unity\Hub\Editor"
    )) {
    if (-not (Test-Path $root)) { continue }
    Get-ChildItem $root -Directory -ErrorAction SilentlyContinue | ForEach-Object {
      $exe = Join-Path $_.FullName 'Editor\Unity.exe'
      if (Test-Path $exe) {
        $candidates += [PSCustomObject]@{ Name = $_.Name; Path = $exe }
      }
    }
  }

  if ($wanted) {
    $exact = $candidates | Where-Object { $_.Name -eq $wanted } | Select-Object -First 1
    if ($exact) { return $exact.Path }
    $sameSeries = $candidates | Where-Object { $_.Name -like '2022.3*' } | Sort-Object Name -Descending | Select-Object -First 1
    if ($sameSeries) {
      Write-Warning "Exact Unity $wanted not found; using $($sameSeries.Name)"
      return $sameSeries.Path
    }
  }

  $any = $candidates | Sort-Object Name -Descending | Select-Object -First 1
  if (-not $any) { throw 'Unity Editor not found. Set UNITY_EDITOR_PATH to Unity.exe' }
  return $any.Path
}

function Get-ProjectUnityProcesses {
  @(Get-CimInstance Win32_Process -Filter "Name = 'Unity.exe'" -ErrorAction SilentlyContinue |
    Where-Object { $_.CommandLine -and $_.CommandLine.Contains('stealth-game-project') })
}

function Clear-StaleUnityLocks {
  $lock = Join-Path $ProjectRoot 'Temp\UnityLockfile'
  $inst = Join-Path $ProjectRoot 'Library\EditorInstance.json'
  if (Test-Path $inst) {
    try {
      $j = Get-Content $inst -Raw | ConvertFrom-Json
      $alive = Get-Process -Id ([int]$j.process_id) -ErrorAction SilentlyContinue
      if (-not $alive) { Remove-Item -Force $inst -ErrorAction SilentlyContinue }
    } catch {
      Remove-Item -Force $inst -ErrorAction SilentlyContinue
    }
  }
  if ((Get-ProjectUnityProcesses).Count -eq 0 -and (Test-Path $lock)) {
    Remove-Item -Force $lock -ErrorAction SilentlyContinue
  }
}

function Get-BuildLogText {
  if (-not (Test-Path $BuildLog)) { return '' }
  try { return [System.IO.File]::ReadAllText($BuildLog) } catch { return '' }
}

New-Item -ItemType Directory -Force -Path $LogDir | Out-Null
Clear-StaleUnityLocks

$index = Join-Path $Dist 'index.html'
$wasm = Join-Path $Dist 'Build\dist.wasm.gz'
$data = Join-Path $Dist 'Build\dist.data.gz'

# Reuse a fresh complete dist to avoid flaky UPM when preview/upload re-invokes this script.
$reuseMinutes = 45
if (-not $env:FORCE_WEBGL_REBUILD -and (Test-Path $index) -and (Test-Path $wasm) -and (Test-Path $data)) {
  $age = (Get-Date) - (Get-Item $index).LastWriteTime
  if ($age.TotalMinutes -lt $reuseMinutes) {
    Write-Host "Reusing fresh WebGL dist ($([int]$age.TotalSeconds)s old): $index"
    exit 0
  }
}

# Stop any leftover project Unity so UPM can bind cleanly.
$leftover = Get-ProjectUnityProcesses
if ($leftover.Count -gt 0) {
  Write-Warning "Stopping leftover Unity: $($leftover.ProcessId -join ', ')"
  foreach ($p in $leftover) {
    Stop-Process -Id $p.ProcessId -Force -ErrorAction SilentlyContinue
  }
  Start-Sleep -Seconds 5
}
Clear-StaleUnityLocks

$Unity = Find-UnityEditor
Write-Host "Using Unity: $Unity"
Write-Host "Project: $ProjectRoot"
Write-Host "Output: $Dist"

for ($attempt = 1; $attempt -le $MaxAttempts; $attempt++) {
  Write-Host "WebGL build attempt $attempt/$MaxAttempts..."
  Clear-StaleUnityLocks

  $busy = Get-ProjectUnityProcesses
  if ($busy.Count -gt 0) {
    Write-Warning "Unity still running (pids=$($busy.ProcessId -join ',')). Waiting..."
    $waitUntil = (Get-Date).AddSeconds(300)
    while ((Get-Date) -lt $waitUntil -and (Get-ProjectUnityProcesses).Count -gt 0) {
      Start-Sleep -Seconds 3
    }
  }

  if (Test-Path $Dist) { Remove-Item -Recurse -Force $Dist }
  New-Item -ItemType Directory -Force -Path $Dist | Out-Null
  if (Test-Path $BuildLog) { Remove-Item -Force $BuildLog }

  # Cool down so Package Manager IPC from prior attempts can release.
  Start-Sleep -Seconds (8 + 5 * $attempt)

  $argString = "-batchmode -nographics -quit -projectPath `"$ProjectRoot`" -buildTarget WebGL -executeMethod $Method -logFile `"$BuildLog`""
  Write-Host "Launching Unity..."
  $null = Start-Process -FilePath $Unity -ArgumentList $argString -PassThru -NoNewWindow

  $deadline = (Get-Date).AddSeconds($BuildTimeoutSec)
  $sawUnity = $false
  $result = 'pending'

  while ((Get-Date) -lt $deadline) {
    Start-Sleep -Seconds 3
    $procs = Get-ProjectUnityProcesses
    if ($procs.Count -gt 0) { $sawUnity = $true }

    $logText = Get-BuildLogText
    $ready = (Test-Path $index) -and $logText.Contains('[WebGLBuilder] Ready:')
    if ($ready) {
      $result = 'success'
      break
    }

    $upmFail = $logText.Contains('Failed to start the Unity Package Manager')
    $finishedFail = $logText.Contains('Application will terminate with return code 1')
    $noUnity = $sawUnity -and ($procs.Count -eq 0)

    if ($upmFail -and ($finishedFail -or $noUnity)) {
      $result = 'upm_fail'
      break
    }

    if ($noUnity -and $logText.Length -gt 0 -and -not (Test-Path $index)) {
      # Editor exited without producing dist.
      Start-Sleep -Seconds 2
      if ((Get-ProjectUnityProcesses).Count -eq 0 -and -not (Test-Path $index)) {
        $result = 'exited'
        break
      }
    }
  }

  Write-Host "attempt=$attempt result=$result index=$(Test-Path $index)"

  if ($result -eq 'success') {
    Write-Host "WebGL build ready: $index"
    exit 0
  }

  # Cleanup before retry
  foreach ($p in Get-ProjectUnityProcesses) {
    Stop-Process -Id $p.ProcessId -Force -ErrorAction SilentlyContinue
  }
  Start-Sleep -Seconds 5
  Clear-StaleUnityLocks

  if ($attempt -eq $MaxAttempts) { break }
  Write-Warning "Build incomplete ($result); retrying..."
}

if (Test-Path $BuildLog) { Get-Content $BuildLog -Tail 60 }
if (-not (Test-Path $index)) {
  throw "Build finished but dist/index.html is missing (see $BuildLog)"
}
throw "Unity WebGL build failed (see $BuildLog)"
