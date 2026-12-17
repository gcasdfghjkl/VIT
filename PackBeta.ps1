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
if ($version -notmatch '^\d+\.\d+\.\d+(?:-beta\.\d+)?$') {throw 'Build a valid release version first'}
$files=@($binary,'JumpBridges.txt','BETA.txt','FEEDBACK.txt','README.md')
foreach ($file in @('BETA.txt','README.md','FEEDBACK.txt')) {
    if (!(Get-Content -Raw -LiteralPath $file).Contains($version)) {throw "Wrong version in $file"}
}
$folder=New-Item -ItemType Directory -Path 'dist' -Force
$leaf="VIT-$version-win-x64.zip"
$zip=Join-Path $folder.FullName $leaf
Compress-Archive -LiteralPath $files -DestinationPath $zip -CompressionLevel Optimal -Force
$archive=[System.IO.Compression.ZipFile]::OpenRead($zip)
try {
    if (Compare-Object @($files | ForEach-Object {[IO.Path]::GetFileName($_)}) $archive.Entries.FullName) {throw 'Unexpected archive contents'}
    foreach ($entry in $archive.Entries) {
        $original=if ($entry.Name -eq 'VIT.exe') {$binary} else {$entry.Name}
        $stream=$entry.Open()
        try {
            if ((Get-FileHash -InputStream $stream).Hash -ne (Get-FileHash -LiteralPath $original).Hash) {throw 'ZIP integrity failure'}
        } finally {$stream.Dispose()}
    }
} finally {$archive.Dispose()}
$hash=(Get-FileHash -LiteralPath $zip -Algorithm SHA256).Hash
"$hash  $leaf" | Set-Content -LiteralPath "$zip.sha256" -Encoding ascii
Write-Output "$leaf $hash"
