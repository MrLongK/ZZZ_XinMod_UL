# 合并自研 mod 的 Config 补丁文件到 ZZZ_XinMod_UL（UTF-8 无 BOM）
$ErrorActionPreference = "Stop"
$mods   = "E:\Steam\steamapps\common\7 Days To Die\Mods"
$newMod = Join-Path $mods "ZZZ_XinMod_UL"
$utf8   = New-Object System.Text.UTF8Encoding($false)
$opt    = [System.Text.RegularExpressions.RegexOptions]::Singleline

function Get-Body([string]$path) {
    $s = [System.IO.File]::ReadAllText($path, [System.Text.Encoding]::UTF8)
    $s = $s.Trim()
    $noDecl = [regex]::Replace($s, '^\s*<\?xml[^?]*\?>\s*', '')
    $stripped = [regex]::Replace($noDecl, '<!--.*?-->', '', $opt)
    $m = [regex]::Match($stripped, '<([A-Za-z_][A-Za-z0-9_]*)\b[^>]*>')
    if (-not $m.Success) { throw "无法解析根标签: $path" }
    $rootName = $m.Groups[1].Value
    $open = [regex]::Match($noDecl, ('<' + $rootName + '\b[^>]*>'))
    if (-not $open.Success) { throw "缺少根开标签 <$rootName>: $path" }
    $bodyStart = $open.Index + $open.Length
    $close = $noDecl.LastIndexOf("</$rootName")
    if ($close -lt $bodyStart) { throw "缺少闭合标签 </$rootName>: $path" }
    return $noDecl.Substring($bodyStart, $close - $bodyStart).Trim()
}

function Count-Ops([string]$text) {
    $n = 0
    foreach ($m in [regex]::Matches($text, '<(append|set|insertAfter|insertBefore|remove|setattribute|removeattribute)\b')) { $n++ }
    return $n
}

$targets = @(
    @{ out="Config\items.xml";          src=@("ZZ_商人\Config\items.xml","ZZZ_XinGuns_ULAdapt\Config\items.xml","ZZZ_传送石碑_UL\Config\items.xml","ZZZ_载具优化_UL\Config\items.xml","ZZz_无限堆叠_ULAdapt\Config\items.xml") }
    @{ out="Config\blocks.xml";         src=@("ZZ_商人\Config\blocks.xml","ZZZ_传送石碑_UL\Config\blocks.xml","ZZZZ_搜刮掉落\Config\blocks.xml","ZZZ_炮台优化\Config\blocks.xml","ZZz_无限堆叠_ULAdapt\Config\blocks.xml") }
    @{ out="Config\buffs.xml";          src=@("ZZ_商人\Config\buffs.xml","ZZZ_XinGuns_ULAdapt\Config\buffs.xml","ZZZ_传送石碑_UL\Config\buffs.xml") }
    @{ out="Config\loot.xml";           src=@("ZZZ_载具优化_UL\Config\loot.xml","ZZZ_StorageDouble_UL\Config\loot.xml","ZZZZ_搜刮掉落\Config\loot.xml") }
    @{ out="Config\recipes.xml";        src=@("ZZZ_XinGuns_ULAdapt\Config\recipes.xml","ZZZ_传送石碑_UL\Config\recipes.xml") }
    @{ out="Config\item_modifiers.xml"; src=@("ZZZ_XinGuns_ULAdapt\Config\item_modifiers.xml","ZZz_无限堆叠_ULAdapt\Config\item_modifiers.xml") }
    @{ out="Config\entityclasses.xml";  src=@("ZZ_界面优化_ULAdapt\Config\entityclasses.xml","ZZZZ_搜刮掉落\Config\entityclasses.xml") }
    @{ out="Config\quests.xml";         src=@("ZZ_商人\Config\quests.xml","ZZZZ_搜刮掉落\Config\quests.xml") }
    @{ out="Config\XUi\windows.xml";    src=@("ZZ_界面优化_ULAdapt\Config\XUi\windows.xml","ZZ_商人\Config\XUi\windows.xml") }
)

Write-Host "===== merge configs (verify op count) ====="
foreach ($t in $targets) {
    $parts = New-Object System.Collections.Generic.List[string]
    $sumIn = 0
    foreach ($rel in $t.src) {
        $p = Join-Path $mods $rel
        if (-not (Test-Path $p)) { Write-Host ("  [missing]" + $rel); continue }
        $body = Get-Body $p
        $sumIn += Count-Ops $body
        $srcName = (Split-Path (Split-Path $rel -Parent) -Leaf)
        $parts.Add("")
        $parts.Add("<!-- ============ source: " + $srcName + " ============ -->")
        $parts.Add($body)
    }
    $outText = "<?xml version=`"1.0`" encoding=`"UTF-8`"?>`n<configs>`n" + ($parts -join "`n") + "`n</configs>`n"
    $sumOut = Count-Ops $outText
    $dest = Join-Path $newMod $t.out
    $dir = Split-Path $dest -Parent
    if (-not (Test-Path $dir)) { New-Item -ItemType Directory -Force -Path $dir | Out-Null }
    [System.IO.File]::WriteAllText($dest, $outText, $utf8)
    $flag = if ($sumIn -eq $sumOut) { "OK" } else { "!!! MISMATCH !!!" }
    Write-Host ("  {0,-30} in={1,-4} out={2,-4} {3}" -f $t.out, $sumIn, $sumOut, $flag)
}

Write-Host "===== copy standalone configs ====="
$copies = @(
    @{ src="ZZ_商人\Config\dialogs.xml";                 dst="Config\dialogs.xml" }
    @{ src="ZZ_商人\Config\traders.xml";                 dst="Config\traders.xml" }
    @{ src="ZZZ_载具优化_UL\Config\vehicles.xml";        dst="Config\vehicles.xml" }
    @{ src="ZZ_界面优化_ULAdapt\Config\XUi\xui.xml";     dst="Config\XUi\xui.xml" }
    @{ src="ZZ_商人\Config\XUi\controls.xml";            dst="Config\XUi\controls.xml" }
    @{ src="ZZZ_建筑自愈\Config\block_regen.xml";        dst="Config\block_regen.xml" }
    @{ src="ZZZ_快捷手势\Config\stack_gestures.xml";     dst="Config\stack_gestures.xml" }
    @{ src="ZZZ_炮台优化\Config\turret_tuner.xml";       dst="Config\turret_tuner.xml" }
    @{ src="ZZZ_自动续火\Config\auto_fuel.xml";          dst="Config\auto_fuel.xml" }
)
foreach ($c in $copies) {
    $src = Join-Path $mods $c.src
    $dst = Join-Path $newMod $c.dst
    if (-not (Test-Path $src)) { Write-Host ("  [missing] " + $c.src); continue }
    $dir = Split-Path $dst -Parent
    if (-not (Test-Path $dir)) { New-Item -ItemType Directory -Force -Path $dir | Out-Null }
    Copy-Item $src $dst -Force
    Write-Host ("  copy {0} -> {1}" -f $c.src, $c.dst)
}

Write-Host "===== merge Localization.txt ====="
$locSrc = @("ZZ_商人\Config\Localization.txt","ZZZ_XinGuns_ULAdapt\Config\Localization.txt","ZZZ_传送石碑_UL\Config\Localization.txt","ZZZ_炮台优化\Config\Localization.txt")
$locOut = Join-Path $newMod "Config\Localization.txt"
$header = $null
$dataLines = New-Object System.Collections.Generic.List[string]
foreach ($rel in $locSrc) {
    $p = Join-Path $mods $rel
    if (-not (Test-Path $p)) { Write-Host ("  [missing] " + $rel); continue }
    $lines = [System.IO.File]::ReadAllLines($p, [System.Text.Encoding]::UTF8)
    if ($lines.Count -eq 0) { continue }
    if ($null -eq $header) { $header = $lines[0] }
    for ($i = 1; $i -lt $lines.Count; $i++) {
        if ($lines[$i].Trim() -ne "") { $dataLines.Add($lines[$i]) }
    }
}
$locLines = New-Object System.Collections.Generic.List[string]
$locLines.Add($header)
$locLines.AddRange($dataLines)
[System.IO.File]::WriteAllText($locOut, ($locLines -join "`r`n") + "`r`n", $utf8)
Write-Host ("  Localization.txt: header 1 + data " + $dataLines.Count + " lines")
Write-Host "ALL DONE."