# Builds X52 Control with the C# compiler that ships with Windows (.NET Framework 4.x): no SDK needed.
#   .\build.ps1                 builds bin\X52Control.exe
#   .\build.ps1 -Diagnostics    also builds the hardware diagnostic tools (see docs\DIAGNOSTICS.md)
#   .\build.ps1 -Package        builds and zips a release into dist\
param([switch]$Diagnostics, [switch]$Package)
$ErrorActionPreference = 'Stop'
$root = $PSScriptRoot
$csc = Join-Path $env:WINDIR 'Microsoft.NET\Framework64\v4.0.30319\csc.exe'
if (-not (Test-Path $csc)) { throw "C# compiler not found at $csc (.NET Framework 4.x is part of Windows 10/11)" }
$bin = Join-Path $root 'bin'
New-Item -ItemType Directory -Force $bin | Out-Null
$common = '/nologo', '/optimize+', '/platform:x64', '/codepage:65001'
$refs = '/r:System.dll', '/r:System.Core.dll', '/r:System.Drawing.dll', '/r:System.Windows.Forms.dll', '/r:System.Web.Extensions.dll'
$core = 'Native.cs', 'X52Driver.cs', 'HidInput.cs', 'Curve.cs', 'Profile.cs', 'MouseEngine.cs' | ForEach-Object { Join-Path $root "src\$_" }

$icon = Join-Path $root 'assets\x52control.ico'
$iconArg = @()
if (Test-Path $icon) { $iconArg = @("/win32icon:$icon") }
$all = Get-ChildItem (Join-Path $root 'src') -Filter *.cs | ForEach-Object { $_.FullName }
& $csc @common /target:winexe "/out:$bin\X52Control.exe" @iconArg @refs @all
if ($LASTEXITCODE -ne 0) { throw 'Build failed' }
Write-Host "Built $bin\X52Control.exe"

if ($Diagnostics) {
    foreach ($tool in Get-ChildItem (Join-Path $root 'diagnostics') -Filter *.cs) {
        $out = Join-Path $bin ($tool.BaseName + '.exe')
        & $csc @common /target:exe "/out:$out" @refs @core $tool.FullName
        if ($LASTEXITCODE -ne 0) { throw "Build failed: $($tool.Name)" }
        Write-Host "Built $out"
    }
    # X52Probe is standalone (raw driver calls, no app code)
    & $csc @common /target:exe "/out:$bin\X52Probe.exe" (Join-Path $root 'tools\X52Probe.cs')
    if ($LASTEXITCODE -ne 0) { throw 'Build failed: X52Probe' }
    Write-Host "Built $bin\X52Probe.exe"
}

if ($Package) {
    $version = (Get-Item "$bin\X52Control.exe").VersionInfo.ProductVersion
    $dist = Join-Path $root 'dist'
    $stage = Join-Path $dist "X52Control-$version"
    Remove-Item $stage -Recurse -Force -ErrorAction SilentlyContinue
    New-Item -ItemType Directory -Force $stage | Out-Null
    Copy-Item "$bin\X52Control.exe", (Join-Path $root 'README.md'), (Join-Path $root 'LICENSE') $stage
    $zip = Join-Path $dist "X52Control-$version-win-x64.zip"
    Remove-Item $zip -ErrorAction SilentlyContinue
    Compress-Archive -Path "$stage\*" -DestinationPath $zip
    Write-Host "Packaged $zip"
}
