param([switch]$Staged)
$ErrorActionPreference='Stop'
Set-Location -LiteralPath $PSScriptRoot
& "$PSScriptRoot\PackBridges.ps1"
$binary=if ($Staged) {'dist\beta\VIT.exe'} else {'VIT.exe'}
$assembly=[Reflection.Assembly]::Load([IO.File]::ReadAllBytes((Resolve-Path $binary).Path))
$embedded=$assembly.GetManifestResourceStream('JumpBridges.json')
if (!$embedded) {throw 'Missing embedded jump bridge manifest; rebuild first'}
try {
    if ((Get-FileHash -InputStream $embedded).Hash -ne (Get-FileHash -LiteralPath 'JumpBridges.json').Hash) {throw 'Jump bridges changed; rebuild first'}
} finally {$embedded.Dispose()}
$version=(Get-Item -LiteralPath $binary).VersionInfo.ProductVersion
if ($version -notmatch '^[0-9]+\.[0-9]+\.[0-9]+(?:\.[0-9]+)?(?:-beta\.[0-9]+)?$') {throw 'Build a valid release version first'}
$notice='.agents\collab\risk-notice.md'
$files=@($binary,'JumpBridges.txt','BETA.txt','FEEDBACK.txt','README.md','HELP.md',$notice)
$risk=$assembly.GetManifestResourceStream('risk-notice.md')
if (!$risk) {throw 'Missing embedded risk notice; rebuild first'}
try {if ((Get-FileHash -InputStream $risk).Hash -ne (Get-FileHash $notice).Hash) {throw 'Risk notice changed; rebuild first'}} finally {$risk.Dispose()}
$manual=$assembly.GetManifestResourceStream('HELP.md')
try {if ((Get-FileHash -InputStream $manual).Hash -ne (Get-FileHash HELP.md).Hash) {throw 'Manual changed; rebuild first'}} finally {$manual.Dispose()}
foreach ($file in @('BETA.txt','README.md','FEEDBACK.txt')) {
    if (!(Get-Content -Raw -LiteralPath $file).Contains($version)) {throw "Wrong version in $file"}
}
$folder=New-Item -ItemType Directory -Path 'dist' -Force
if ($version -notmatch '-beta') {
    $guide=Join-Path $folder.FullName 'QuickStart.txt'
    Copy-Item -LiteralPath 'BETA.txt' -Destination $guide -Force
    $files[2]=$guide
}
$leaf="VIT-$version-win-x64.zip"
$zip=Join-Path $folder.FullName $leaf
Compress-Archive -LiteralPath $files -DestinationPath $zip -CompressionLevel Optimal -Force
$archive=[System.IO.Compression.ZipFile]::OpenRead($zip)
try {
    if (Compare-Object @($files | ForEach-Object {[IO.Path]::GetFileName($_)}) $archive.Entries.FullName) {throw 'Unexpected archive contents'}
    foreach ($entry in $archive.Entries) {
        $original=if ($entry.Name -eq 'VIT.exe') {$binary} elseif ($entry.Name -eq 'QuickStart.txt') {'BETA.txt'} elseif ($entry.Name -eq 'risk-notice.md') {$notice} else {$entry.Name}
        $stream=$entry.Open()
        try {
            if ((Get-FileHash -InputStream $stream).Hash -ne (Get-FileHash -LiteralPath $original).Hash) {throw 'ZIP integrity failure'}
        } finally {$stream.Dispose()}
    }
} finally {$archive.Dispose()}
$hash=(Get-FileHash -LiteralPath $zip -Algorithm SHA256).Hash
"$hash  $leaf" | Set-Content -LiteralPath "$zip.sha256" -Encoding ascii
Write-Output "$leaf $hash"
