param([switch]$Test,[switch]$Online,[switch]$Staged)
$ErrorActionPreference = "Stop"
Set-Location -LiteralPath $PSScriptRoot
& "$PSScriptRoot\MakeIcon.ps1"
$fx = "$env:windir\Microsoft.NET\Framework64\v4.0.30319"
$refs = @('System','System.Core','System.Drawing','System.Runtime','System.Runtime.WindowsRuntime','System.Security','System.Web','System.Net.Http','System.Web.Extensions','System.Windows.Forms','System.Xaml','System.Xml','WPF\WindowsBase','WPF\PresentationCore','WPF\PresentationFramework')
$common = @('/nologo','/optimize+','/platform:x64','/codepage:65001','/win32manifest:app.manifest')
$common += $refs | ForEach-Object { "/reference:$fx\$_.dll" }
$common += @('Foundation','Media','Graphics','Globalization','Storage') | ForEach-Object { "/reference:$env:windir\System32\WinMetadata\Windows.$_.winmd" }
$common += @('/resource:Universe.tsv','Chart.cs','Projection.cs','/resource:Projection.tsv','Tactical.cs','Chat.cs','ChannelIntel.cs','IntelOverlay.cs','Space.cs','Reports.cs','Intel.cs','RosterCount.cs','Location.cs','/resource:Location.xaml','/resource:Main.xaml','/resource:Slot.xaml','/resource:Tune.xaml','/resource:Sample.xaml','App.cs','Splash.cs','Monitor.cs','Lookup.cs')
$common += @('/resource:SoundHistory.xaml','/resource:About.xaml','SoundHistory.cs','SoundPolicy.cs','CaptureGuard.cs','PilotLinks.cs','Bridges.cs','World.cs','Navigation.cs','Threat.cs','Workspace.cs','/resource:Dotlan.tsv','Ships.cs','/resource:Ships.tsv')
$common += @('/win32icon:VIT.ico','/resource:VIT.ico','/resource:VIT.xaml','/resource:Wordmark.xaml','Desktop.cs')
$common += 'ScreenLog.cs'
$common += 'Themes.cs'
$common += @('/resource:fonts\LXGWMarkerGothic.ttf,LXGWMarkerGothic.ttf','/resource:fonts\ZCOOLKuaiLe.ttf,ZCOOLKuaiLe.ttf')
$output='VIT.exe'
if ($Staged) {
    New-Item -ItemType Directory -Force -Path 'dist\beta' | Out-Null
    $output='dist\beta\VIT.exe'
}
& "$fx\csc.exe" /target:winexe "/out:$output" @common
if ($LASTEXITCODE) { throw 'Build failed' }
if ($Test) {
    if (!(Test-Path -LiteralPath 'check')) { New-Item -ItemType Directory -Path 'check' | Out-Null }
    & "$fx\csc.exe" /target:exe /main:LocalWatch.Tests /out:check\Tests.exe @common Tests.cs
    if ($LASTEXITCODE) { throw 'Test build failed' }
    if ($Online) { & .\check\Tests.exe online } else { & .\check\Tests.exe }
    if ($LASTEXITCODE) { throw 'Tests failed' }
}
Write-Host "Built $output"
