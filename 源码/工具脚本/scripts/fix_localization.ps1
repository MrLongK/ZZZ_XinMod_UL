# 修正 Localization.txt：统一 19 列（7 列源补齐到 schinese=第18列）
$ErrorActionPreference = "Stop"
$mods   = "E:\Steam\steamapps\common\7 Days To Die\Mods"
$newMod = Join-Path $mods "ZZZ_XinMod_UL"
$utf8   = New-Object System.Text.UTF8Encoding($false)

$header19 = "Key,File,Type,UsedInMainMenu,NoTranslate,english,Context / Alternate Text,german,spanish,french,italian,japanese,koreana,polish,brazilian,russian,turkish,schinese,tchinese"

$sources = @(
    "ZZ_商人\Config\Localization.txt",
    "ZZZ_XinGuns_ULAdapt\Config\Localization.txt",
    "ZZZ_传送石碑_UL\Config\Localization.txt",
    "ZZZ_炮台优化\Config\Localization.txt"
)

$out = New-Object System.Collections.Generic.List[string]
foreach ($rel in $sources) {
    $p = Join-Path $mods $rel
    if (-not (Test-Path $p)) { Write-Host ("[missing] " + $rel); continue }
    $lines = [System.IO.File]::ReadAllLines($p, [System.Text.Encoding]::UTF8)
    if ($lines.Count -eq 0) { continue }
    $hdr = $lines[0]
    $comma = [regex]::Matches($hdr, ',').Count
    $is7 = ($comma -le 7)   # 7 列表头（schinese 在第 7 列）
    $dn = 0
    for ($i = 1; $i -lt $lines.Count; $i++) {
        $line = $lines[$i]
        if ($line.Trim() -eq "") { continue }
        if (-not $is7) {
            # 已是 19 列，原样
            $out.Add($line)
        } else {
            $s = $line -split ','
            if ($s.Count -lt 7) { Write-Host ("  [警告] 字段不足7: " + $line.Substring(0, [Math]::Min(40, $line.Length))); continue }
            $row = New-Object System.Collections.Generic.List[string]
            $row.Add($s[0]); $row.Add($s[1]); $row.Add($s[2]); $row.Add($s[3]); $row.Add($s[4]); $row.Add($s[5])
            for ($k = 0; $k -lt 11; $k++) { $row.Add("") }
            $row.Add($s[6])
            $row.Add("")
            $out.Add(($row -join ","))
        }
        $dn++
    }
    $typ = if ($is7) { "7列->补" } else { "19列原样" }
    Write-Host ("  {0,-28} {1} data={2}" -f (Split-Path (Split-Path $rel -Parent) -Leaf), $typ, $dn)
}

$final = New-Object System.Collections.Generic.List[string]
$final.Add($header19)
$final.AddRange($out)
$dest = Join-Path $newMod "Config\Localization.txt"
[System.IO.File]::WriteAllText($dest, ($final -join "`r`n") + "`r`n", $utf8)
Write-Host ("Localization.txt 已重写：表头19列 + 数据 {0} 行" -f $out.Count)