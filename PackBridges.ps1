$ErrorActionPreference='Stop'
$inputFile=Join-Path $PSScriptRoot 'JumpBridges.txt'
$outputFile=Join-Path $PSScriptRoot 'JumpBridges.json'
$utf8=New-Object System.Text.UTF8Encoding($false,$true)
$text=$utf8.GetString([IO.File]::ReadAllBytes($inputFile)).TrimStart([char]0xfeff).Replace("`r`n","`n").Replace("`r","`n").TrimEnd("`n")+"`n"
if ($utf8.GetByteCount($text) -gt 512KB) {throw 'JumpBridges.txt too large'}
# Match Routes.Parse: plotted systems only, case insensitive, one bidirectional edge per pair.
$ids=@{}
foreach ($line in [IO.File]::ReadLines((Join-Path $PSScriptRoot 'Universe.tsv'),$utf8)) {
    $fields=$line.Split("`t")
    if ($fields[4] -and $fields[5]) {
        $ids[$fields[1]]=$fields[0]
        if ($fields[2]) {$ids[$fields[2]]=$fields[0]}
    }
}
$seen=@{}
$rows=New-Object 'System.Collections.Generic.List[string]'
$lines=$text.Split("`n")
if ($lines.Length -gt 6001) {throw 'Too many jump bridge lines'}
foreach ($line in $lines) {
    if ($line.Length -gt 512 -or $line.Contains([char]0)) {throw 'Invalid jump bridge line'}
    $row=$line.Split('#')[0].Trim()
    if (!$row) {continue}
    $parts=$row -split '\s*(?:<=>|<->|->|\u00bb|\u2194|\u2192|,|\uff0c|;|\||\t|\s+-\s+)\s*'
    if ($parts.Length -eq 1) {$parts=$row -split '\s+'}
    if ($parts.Length -ne 2) {throw "Invalid jump bridge: $row"}
    $a=$ids[$parts[0]]; $b=$ids[$parts[1]]
    if (!$a -or !$b -or $a -eq $b) {throw "Unknown or identical endpoints: $row"}
    $key=if ($a -lt $b) {"$a/$b"} else {"$b/$a"}
    if ($seen.ContainsKey($key)) {throw "Duplicate jump bridge: $row"}
    $seen[$key]=$true
    $rows.Add(('| {0} | `{1}` | `{2}` |' -f $seen.Count,$parts[0],$parts[1]))
}
if (!$seen.Count) {throw 'Empty jump bridge list'}
$sha=[Security.Cryptography.SHA256]::Create()
try {$digest=[BitConverter]::ToString($sha.ComputeHash($utf8.GetBytes($text))).Replace('-','').ToLowerInvariant()}
finally {$sha.Dispose()}
$utc=[DateTime]::UtcNow
$format="yyyy-MM-dd'T'HH:mm:ss'Z'"
$culture=[Globalization.CultureInfo]::InvariantCulture
$changed=$true
if (Test-Path -LiteralPath $outputFile) {
    $previous=[IO.File]::ReadAllText($outputFile,$utf8) | ConvertFrom-Json
    $stamp=if ($previous.updatedUtc -is [datetime]) {$previous.updatedUtc.ToUniversalTime()} else {
        [DateTime]::ParseExact($previous.updatedUtc,$format,$culture,[Globalization.DateTimeStyles]::AssumeUniversal -bor [Globalization.DateTimeStyles]::AdjustToUniversal)
    }
    if ($stamp -gt $utc.AddMinutes(5)) {throw 'Jump bridge clock moved backwards'}
    if ($previous.sha256 -ceq $digest -and $previous.text -ceq $text -and $previous.count -eq $seen.Count) {$changed=$false; $utc=$stamp}
    elseif ($utc -lt $stamp.AddSeconds(1)) {$utc=$stamp.AddSeconds(1)}
}
$json=[ordered]@{updatedUtc=$utc.ToString($format,$culture);sha256=$digest;count=$seen.Count;text=$text} | ConvertTo-Json -Compress
if ($utf8.GetByteCount($json)+1 -gt 512KB) {throw 'Jump bridge manifest too large'}
if ($changed) {[IO.File]::WriteAllText($outputFile,$json+"`n",$utf8)}
$page=Join-Path $PSScriptRoot 'JumpBridges.md'
$md=@('# VIT · 作者跳桥清单','',('**{0} 条双向线路** · 更新于 {1} UTC' -f $seen.Count,$utc.ToString('yyyy-MM-dd HH:mm:ss',$culture)),'',
    '由冬玥喵个人维护，实际通行权限请在游戏内确认。可以自行修改程序目录下的 [JumpBridges.txt](JumpBridges.txt)，再点「跳桥 → 重读清单」。本地修改不会被自动更新覆盖。','',
    '[客户端更新清单](JumpBridges.json) · [变更记录](https://github.com/gcasdfghjkl/VIT/commits/main/JumpBridges.txt)','',
    '| 序号 | 星系 A | 星系 B |','| ---: | --- | --- |')+$rows.ToArray()+@('',('`SHA-256: '+$digest+'`'))
$content=($md -join "`n")+"`n"
if (!(Test-Path -LiteralPath $page) -or [IO.File]::ReadAllText($page,$utf8) -cne $content) {[IO.File]::WriteAllText($page,$content,$utf8)}
