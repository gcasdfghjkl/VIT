param([switch]$Test,[switch]$Online,[switch]$Staged,[switch]$LegacyCsc,[ValidateNotNullOrEmpty()][string]$Module)
$ErrorActionPreference = "Stop"
Set-Location -LiteralPath $PSScriptRoot
$modules = Import-PowerShellDataFile -LiteralPath "$PSScriptRoot\Modules.psd1"
if ($Module -and !$modules.ContainsKey($Module)) { throw "Unknown module '$Module'. Choose: $(($modules.Keys | Sort-Object) -join ', ')" }
if ($Module -and !$Test) { throw '-Module requires -Test' }
& "$PSScriptRoot\MakeIcon.ps1"
& "$PSScriptRoot\PackBridges.ps1"
$fx = "$env:windir\Microsoft.NET\Framework64\v4.0.30319"
$refs = @('System','System.Core','System.Drawing','System.Runtime','System.Runtime.WindowsRuntime','System.Security','System.Web','System.Net.Http','System.Web.Extensions','System.Windows.Forms','System.Xaml','System.Xml','WPF\WindowsBase','WPF\PresentationCore','WPF\PresentationFramework')
$common = @('/nologo','/optimize+','/platform:x64','/codepage:65001','/win32manifest:app.manifest')
# Roslyn is a build-time tool only. Never reference the SDK's runtime assemblies.
$compiler = "$fx\csc.exe"
$compilerArgs = @()
if (!$LegacyCsc) {
    foreach ($root in @("$env:LOCALAPPDATA\Microsoft\dotnet", "$env:ProgramFiles\dotnet")) {
        if (!(Test-Path -LiteralPath "$root\dotnet.exe")) { continue }
        $sdk = Get-ChildItem -LiteralPath "$root\sdk" -Directory -ErrorAction SilentlyContinue |
            Where-Object { $_.Name -match '^\d+\.\d+\.\d+' -and (Test-Path -LiteralPath "$($_.FullName)\Roslyn\bincore\csc.dll") } |
            Sort-Object { [version]($_.Name -split '-')[0] } -Descending | Select-Object -First 1
        if (!$sdk) { continue }
        $compiler = "$root\dotnet.exe"
        $compilerArgs = @("$($sdk.FullName)\Roslyn\bincore\csc.dll",'/noconfig','/nostdlib+','/langversion:5','/deterministic',"/reference:$fx\mscorlib.dll")
        break
    }
}
Write-Host "Compiler: $compiler $($compilerArgs[0])"
$refs += 'System.IO.Compression'
$common += $refs | ForEach-Object { "/reference:$fx\$_.dll" }
$common += @('Foundation','Media','Graphics','Globalization','Storage') | ForEach-Object { "/reference:$env:windir\System32\WinMetadata\Windows.$_.winmd" }
$common += '/win32icon:VIT.ico'
$testSources = @('Tests.cs')
foreach ($name in ($modules.Keys | Sort-Object)) {
    $entry = $modules[$name]
    $common += $entry.Sources
    foreach ($resource in $entry.Resources) { $common += "/resource:$resource" }
    $testSources += $entry.Tests
}
$output='VIT.exe'
if ($Staged) {
    New-Item -ItemType Directory -Force -Path 'dist\beta' | Out-Null
    $output='dist\beta\VIT.exe'
}
& $compiler @compilerArgs /target:winexe "/out:$output" @common
if ($LASTEXITCODE) { throw 'Build failed' }
if ($Test) {
    if (!(Test-Path -LiteralPath 'check')) { New-Item -ItemType Directory -Path 'check' | Out-Null }
    & $compiler @compilerArgs /target:exe /main:LocalWatch.Tests /out:check\Tests.exe @common @testSources
    if ($LASTEXITCODE) { throw 'Test build failed' }
    $testArgs = @()
    if ($Module) { $testArgs += $Module }
    if ($Online) { $testArgs += 'online' }
    & .\check\Tests.exe @testArgs
    if ($LASTEXITCODE) { throw 'Tests failed' }
}
Write-Host "Built $output"
