#Requires -Version 5.1
<#
.SYNOPSIS
  Build this Unity project to WebGL under ./dist for Zaohua Game Builder preview/upload.
.NOTES
  Override editor with $env:UNITY_EDITOR_PATH if needed.
#>
$ErrorActionPreference = 'Stop'
$ProjectRoot = $PSScriptRoot
$Dist = Join-Path $ProjectRoot 'dist'
$LogDir = Join-Path $ProjectRoot 'Logs'
$BuildLog = Join-Path $LogDir 'webgl-build.log'
$Method = 'StealthPrototype.Editor.WebGLBuilder.BuildWebGL'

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

New-Item -ItemType Directory -Force -Path $LogDir | Out-Null
if (Test-Path $Dist) { Remove-Item -Recurse -Force $Dist }
New-Item -ItemType Directory -Force -Path $Dist | Out-Null

$Unity = Find-UnityEditor
Write-Host "Using Unity: $Unity"
Write-Host "Project: $ProjectRoot"
Write-Host "Output: $Dist"

& $Unity `
  -batchmode `
  -nographics `
  -quit `
  -projectPath $ProjectRoot `
  -buildTarget WebGL `
  -executeMethod $Method `
  -logFile $BuildLog

if ($LASTEXITCODE -ne 0) {
  if (Test-Path $BuildLog) { Get-Content $BuildLog -Tail 80 }
  throw "Unity WebGL build failed with exit code $LASTEXITCODE (see $BuildLog)"
}

$index = Join-Path $Dist 'index.html'
if (-not (Test-Path $index)) {
  if (Test-Path $BuildLog) { Get-Content $BuildLog -Tail 80 }
  throw "Build finished but dist/index.html is missing"
}

Write-Host "WebGL build ready: $index"
exit 0
