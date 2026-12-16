# PowerShell 7. Build a small bilingual resource from CCP's static data.
param([string]$Release='20261211T110725Z',[switch]$Download)
$ErrorActionPreference='Stop'
Set-Location -LiteralPath $PSScriptRoot
if($Download){
    if(!(Test-Path check)){New-Item -ItemType Directory -Path check | Out-Null}
    foreach($name in 'groups','types'){
        Invoke-WebRequest "https://sde.evetech.net/tranquility/$Release/$name.jsonl" -OutFile "check/ship-$name.jsonl"
    }
}
function Open-ShipDataset([string]$name) {
    $stream=[IO.File]::OpenRead((Resolve-Path "check/ship-$name.jsonl"))
    $gzip=$stream.ReadByte() -eq 31 -and $stream.ReadByte() -eq 139
    $stream.Position=0
    if($gzip){$stream=[IO.Compression.GZipStream]::new($stream,[IO.Compression.CompressionMode]::Decompress)}
    return [IO.StreamReader]::new($stream)
}
$groups=@{}
$src=Open-ShipDataset groups
try{
    while($null -ne ($line=$src.ReadLine())){
        if($line -notmatch '"categoryID":6,'){continue}
        $group=ConvertFrom-Json -InputObject $line -AsHashtable
        $groups[[string]$group.groupID]=$group.name.en
    }
}finally{$src.Dispose()}
$src=Open-ShipDataset types
try{
    $rows=while($null -ne ($line=$src.ReadLine())){
        if($line -notmatch '"groupID":(\d+)' -or !$groups.ContainsKey($Matches[1])){continue}
        $ship=ConvertFrom-Json -InputObject $line -AsHashtable
        if($ship.published -and $ship.name.en){
            ($ship.typeID,$ship.name.en,$ship.name.zh,$groups[[string]$ship.groupID]) -join [char]9
        }
    }
}finally{$src.Dispose()}
if($rows.Count -lt 340 -or !($rows -match '\tProspect\t')){throw 'Incomplete ship list'}
$rows | Set-Content Ships.tsv -Encoding utf8NoBOM
