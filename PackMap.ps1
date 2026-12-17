# Offline snapshot, CCP EVE SDE 20261211T110725Z. Run with PowerShell 7.
param([string]$Release='20261211T110725Z',[switch]$Download)
$ErrorActionPreference='Stop'
Set-Location -LiteralPath $PSScriptRoot
if($Download) {
    if(!(Test-Path check)){New-Item -ItemType Directory -Path check | Out-Null}
    foreach($pair in @{systems='mapSolarSystems';gates='mapStargates';regions='mapRegions';constellations='mapConstellations';factions='factions'}.GetEnumerator()){
        Invoke-WebRequest "https://sde.evetech.net/tranquility/$Release/$($pair.Value).jsonl" -OutFile "check/$($pair.Key).jsonl"
    }
}
$regions=@{};$regionalOwners=@{};$constOwners=@{};$factions=@{}
Get-Content check/factions.jsonl | ConvertFrom-Json -AsHashtable | ForEach-Object { $factions[$_.factionID]=$_.name.zh }
$constNames=@{}
Get-Content check/constellations.jsonl | ConvertFrom-Json -AsHashtable | ForEach-Object { $constOwners[$_.constellationID]=$_.factionID; $constNames[$_.constellationID]=$_.name.zh ?? $_.name.en }
Get-Content check/regions.jsonl | ConvertFrom-Json -AsHashtable | ForEach-Object { $regions[[string]$_.regionID]=$_.name.zh ?? $_.name.en; $regionalOwners[$_.regionID]=$_.factionID }
$edges=@{}
Get-Content check/gates.jsonl | ConvertFrom-Json -AsHashtable | ForEach-Object {
    $id=[string]$_.solarSystemID
    $edges[$id]=@($edges[$id])+[string]$_.destination.solarSystemID
}
$lines=Get-Content check/systems.jsonl | ConvertFrom-Json -AsHashtable | ForEach-Object {
    $x='';$y=''
    if($_.position2D) {
        $x=[int]($_.position2D.x / 9.46073e11)
        $y=[int]($_.position2D.y / 9.46073e11)
    }
    $id=[string]$_.solarSystemID
    $owner=$_.factionID ?? $constOwners[$_.constellationID] ?? $regionalOwners[$_.regionID] ?? 0
    ($id,$_.name.en,$_.name.zh,$regions[[string]$_.regionID],$x,$y,([int]($_.securityStatus*1000)),($edges[$id] -join ','),([long]($_.position.x/10000)),([long]($_.position.y/10000)),([long]($_.position.z/10000)),$owner,$factions[$owner],$_.constellationID,$constNames[$_.constellationID]) -join [char]9
}
if($lines.Count -lt 5000){throw 'Incomplete map data'}
$lines | Set-Content Universe.tsv -Encoding utf8NoBOM
