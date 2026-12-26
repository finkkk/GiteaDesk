$ErrorActionPreference = 'Stop'

$projDir = $PSScriptRoot
$fwDir = Join-Path $env:WINDIR 'Microsoft.NET\Framework64\v4.0.30319'
$csc = Join-Path $fwDir 'csc.exe'
$wpfDir = Join-Path $fwDir 'WPF'

if (-not (Test-Path $csc)) {
    throw "csc.exe not found at $csc"
}

$refs = @(
    "/r:$fwDir\System.dll",
    "/r:$fwDir\System.Core.dll",
    "/r:$fwDir\System.Drawing.dll",
    "/r:$fwDir\System.Windows.Forms.dll",
    "/r:$fwDir\System.Management.dll",
    "/r:$fwDir\System.Xaml.dll",
    "/r:$wpfDir\WindowsBase.dll",
    "/r:$wpfDir\PresentationCore.dll",
    "/r:$wpfDir\PresentationFramework.dll"
)

$sources = @(
    "$projDir\IconHelper.cs",
    "$projDir\Settings.cs",
    "$projDir\GiteaConfig.cs",
    "$projDir\GiteaInstaller.cs",
    "$projDir\GiteaManager.cs",
    "$projDir\UiTheme.cs",
    "$projDir\TrayController.cs",
    "$projDir\MainWindow.cs",
    "$projDir\Program.cs"
)

$tempExe = Join-Path $projDir 'GiteaDesk_tmp.exe'
$icoPath = Join-Path $projDir 'app.ico'
$outExe = Join-Path $projDir 'GiteaDesk.exe'
$manifest = Join-Path $projDir 'app.manifest'

Write-Host 'Step 1: Compiling temporary binary to generate multi-size app.ico...'
& $csc /nologo /codepage:65001 /target:winexe /optimize+ /platform:x64 /out:$tempExe $refs $sources
if ($LASTEXITCODE -ne 0) { throw "Temp compile failed ($LASTEXITCODE)" }

Write-Host 'Step 2: Generating app.ico...'
Start-Process -FilePath $tempExe -ArgumentList "--gen-icon `"$icoPath`"" -Wait -NoNewWindow
Remove-Item -LiteralPath $tempExe -Force -ErrorAction SilentlyContinue
if (-not (Test-Path $icoPath)) { throw "app.ico generation failed" }

Write-Host 'Step 3: Compiling final GiteaDesk.exe with embedded icon and DPI manifest...'
& $csc /nologo /codepage:65001 /target:winexe /optimize+ /platform:x64 /win32icon:$icoPath /win32manifest:$manifest /out:$outExe $refs $sources
if ($LASTEXITCODE -ne 0) { throw "Final compile failed ($LASTEXITCODE)" }

$fi = Get-Item -LiteralPath $outExe
Write-Host ("Built successfully: {0} ({1:N0} bytes)" -f $fi.FullName, $fi.Length)
