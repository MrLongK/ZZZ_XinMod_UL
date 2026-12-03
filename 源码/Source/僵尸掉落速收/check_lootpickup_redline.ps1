# ============================================================================
#  check_lootpickup_redline.ps1 -- 红线静态自检（每次改完 LootPickup.cs 都要跑）
#
#  断言：源码里不存在"取世界容器"的调用。这是「只收僵尸掉落、绝不搜箱子」
#  这条红线的结构性保证 —— 只要这几类 API 一次都没被调用，就注定碰不到箱子。
#
#  检查口径（避免误报）：
#    ① 先剥掉行内 // 注释后剩下的代码；
#    ② 只匹配**调用/类型引用形态**（名字后紧跟左括号），所以日志字符串里
#       "从未调用 World.GetTileEntity" 这种否定描述不会命中。
#
#  退出码：0 = 通过；1 = 发现违规。
# ============================================================================
$ErrorActionPreference = "Stop"

$src = Join-Path $PSScriptRoot "LootPickup.cs"
if (-not (Test-Path $src)) { Write-Host "missing source: $src"; exit 1 }

# 禁止出现的 API（正则：名字后必须紧跟左括号 = 真调用/真实例化）
$forbidden = @(
    '\bGetTileEntity\s*\(',
    '\bGetTileEntitiesInBounds\s*\(',
    '\bGetSelfOrFeature\s*\(',
    '\blootContainerOpened\b',
    '\bITileEntityLootable\b'
)

$violations = New-Object System.Collections.Generic.List[string]
$lineNo = 0

foreach ($raw in Get-Content -Path $src -Encoding UTF8) {
    $lineNo++
    $code = $raw
    $idx = $code.IndexOf("//")
    if ($idx -ge 0) { $code = $code.Substring(0, $idx) }
    foreach ($f in $forbidden) {
        if ([regex]::IsMatch($code, $f)) {
            $violations.Add("L${lineNo}: 命中禁用 API 模式 $f -> $($raw.Trim())")
        }
    }
}

# 正向断言：数据源必须仍然是实体表
$mustHave = "World.Entities.list"
$found = $false
foreach ($raw in Get-Content -Path $src -Encoding UTF8) {
    $code = $raw
    $idx = $code.IndexOf("//")
    if ($idx -ge 0) { $code = $code.Substring(0, $idx) }
    if ($code.Contains($mustHave)) { $found = $true; break }
}
if (-not $found) { $violations.Add("缺少必要入口「$mustHave」（数据源必须是实体表）") }

if ($violations.Count -gt 0) {
    Write-Host "=== 红线自检失败 ==="
    $violations | ForEach-Object { Write-Host "  $_" }
    exit 1
}

Write-Host "红线自检通过：源码只扫实体表（World.Entities.list），未调用任何世界容器 API。"
exit 0
