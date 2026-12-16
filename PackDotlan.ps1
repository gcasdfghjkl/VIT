# Extract only system anchor positions from a local SMT source archive.
param([string]$Archive='check/smtdocs.zip')
$ErrorActionPreference='Stop'
Set-Location -LiteralPath $PSScriptRoot
$systems=@{}
Get-Content Universe.tsv | ForEach-Object {
    $fields=$_.Split([char]9)
    $systems[$fields[0]]=$fields[3].Replace(' ','_')
}
$zip=[IO.Compression.ZipFile]::OpenRead((Resolve-Path $Archive))
try {
    $lines=foreach($entry in $zip.Entries){
        if($entry.FullName -notlike '*/EVEData/data/SourceMaps/dotlan/*.svg'){continue}
        $name=[IO.Path]::GetFileNameWithoutExtension($entry.Name)
        $reader=[IO.StreamReader]::new($entry.Open())
        try {$svg=$reader.ReadToEnd()} finally {$reader.Dispose()}
        foreach($m in [regex]::Matches($svg,'<use id="sys(\d+)" x="([-\d.]+)" y="([-\d.]+)"')){
            $id=$m.Groups[1].Value
            if($systems[$id] -eq $name){($id,$m.Groups[2].Value,$m.Groups[3].Value) -join [char]9}
        }
    }
    if($lines.Count -lt 4800){throw "Incomplete layout $($lines.Count)"}
    $lines | Sort-Object -Unique | Set-Content Dotlan.tsv -Encoding utf8NoBOM
} finally {$zip.Dispose()}
