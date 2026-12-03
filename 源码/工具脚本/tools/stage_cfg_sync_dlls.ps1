# 一次性脚本：重编 + 暂存 5 个「内嵌配置名未同步」的 DLL。
#
# 背景（2026-11-03 实机日志证实）：
#   Config\ 下的私有配置加了功能编号前缀（auto_fuel.xml → 5_auto_fuel.xml 等），
#   但已编译的 DLL 把配置名写死在元数据里，只改名没重编 ⇒ 运行时读不到
#   ⇒ 静默用内置默认值（TurretTuner 甚至自己生成了一个旧名默认配置），
#   玩家自定义数值全部被忽略。实机日志证据：
#     [自动补给] 配置：config file not found, using defaults: ...\Config\auto_fuel.xml
#     [炮台优化 TurretTuner] 配置文件不存在，使用内置默认值: ...\Config\turret_tuner.xml
#     [自动吃喝] 找不到配置文件 ...\Config\auto_eat_drink.xml，使用内置默认值
#
# 做法：源码常量已改成新名，重编即可；产物暂存为 .dll.new，
# 由 deploy_recursive_watchdog.ps1 在游戏退出后换入（递归版能覆盖 plugins\）。

$ErrorActionPreference = "Stop"

$gameRoot = "E:\Steam\steamapps\common\7 Days To Die"
$managed  = Join-Path $gameRoot "7DaysToDie_Data\Managed"
$harmony  = Join-Path $gameRoot "Mods\0_TFP_Harmony\0Harmony.dll"
$compiler = "C:\Program Files (x86)\Microsoft Visual Studio\2022\BuildTools\MSBuild\Current\Bin\Roslyn\csc.exe"
$modDir   = Join-Path $gameRoot "Mods\ZZZ_XinMod_UL"
$srcRoot  = Join-Path $modDir "Source"

# 产物已就位（由各 build.ps1 编出）→ 直接暂存
$ready = @(
    @{ Src = Join-Path $srcRoot "5_建造与方块_自动续火\tools\build\AutoFuel.dll";
       Dst = Join-Path $modDir "plugins\AutoFuel.dll";      ExpectCfg = "5_auto_fuel.xml" },
    @{ Src = Join-Path $srcRoot "7_性能与工具_快捷手势\tools\build\StackGestures.dll";
       Dst = Join-Path $modDir "plugins\StackGestures.dll";  ExpectCfg = "7_stack_gestures.xml" },
    @{ Src = Join-Path $srcRoot "5_建造与方块_炮台优化\tools\build\TurretTuner.dll";
       Dst = Join-Path $modDir "plugins\TurretTuner.dll";    ExpectCfg = "5_turret_tuner.xml" }
)

# BlockRegen 产物在 ASCII 临时目录
$ready += @{
    Src = "C:\Users\Administrator\AppData\Local\Temp\zzz_blockregen_build\BlockRegen.dll"
    Dst = Join-Path $modDir "plugins\BlockRegen.dll"
    ExpectCfg = "5_block_regen.xml"
}

function Find-Bytes([byte[]]$hay, [byte[]]$needle) {
    for ($i = 0; $i -le $hay.Length - $needle.Length; $i++) {
        $m = $true
        for ($j = 0; $j -lt $needle.Length; $j++) {
            if ($hay[$i + $j] -ne $needle[$j]) { $m = $false; break }
        }
        if ($m) { return $true }
    }
    return $false
}

function Test-EmbeddedName([string]$dll, [string]$expect) {
    # .NET 字符串常量可能存成 ASCII（#Strings 堆）或 UTF-16LE（#US 用户字符串堆），
    # 两种都要搜。不能用 Encoding.Unicode.GetString：它在字节流里的对齐位置
    # 不固定，解出来的字符串是乱码。
    $bytes = [System.IO.File]::ReadAllBytes($dll)
    $a = [System.Text.Encoding]::ASCII.GetBytes($expect)
    if (Find-Bytes $bytes $a) { return $true }
    $u = [System.Text.Encoding]::Unicode.GetBytes($expect)
    return (Find-Bytes $bytes $u)
}

foreach ($r in $ready) {
    if (-not (Test-Path $r.Src)) { throw "build artifact missing: $($r.Src)" }
    if (-not (Test-EmbeddedName $r.Src $r.ExpectCfg)) {
        throw "config name not embedded (expected $($r.ExpectCfg)): $($r.Src)"
    }
    $newPath = $r.Dst + ".new"
    Copy-Item $r.Src $newPath -Force
    Write-Host ("staged: " + (Split-Path -Leaf $r.Dst) + ".new   embeds=" + $r.ExpectCfg)
}

# ---- AutoEatDrink：没有 build 脚本，单独编译 ----
$aeSrc = Get-ChildItem -Path $srcRoot -Directory -ErrorAction SilentlyContinue |
    ForEach-Object { Get-ChildItem -Path $_.FullName -Filter "AutoEatDrink.cs" -Recurse -ErrorAction SilentlyContinue } |
    Select-Object -First 1
if (-not $aeSrc) { throw "AutoEatDrink.cs not found" }

$aeStage = "C:\Users\Administrator\AppData\Local\Temp\zzz_autoeatdrink_build"
if (Test-Path $aeStage) { Remove-Item $aeStage -Recurse -Force }
New-Item -ItemType Directory -Path $aeStage -Force | Out-Null
$aeCs = Join-Path $aeStage "AutoEatDrink.cs"
Copy-Item $aeSrc.FullName $aeCs -Force
$aeDll = Join-Path $aeStage "AutoEatDrink.dll"
$aeLog = Join-Path $aeStage "build.log"

$aeOut = & $compiler /noconfig /nostdlib /target:library /codepage:65001 "/out:$aeDll" `
    "/reference:$managed\mscorlib.dll" `
    "/reference:$managed\System.dll" `
    "/reference:$managed\System.Core.dll" `
    "/reference:$managed\System.Xml.dll" `
    "/reference:$managed\netstandard.dll" `
    "/reference:$managed\UnityEngine.dll" `
    "/reference:$managed\UnityEngine.CoreModule.dll" `
    "/reference:$harmony" `
    "/reference:$managed\Assembly-CSharp.dll" `
    "/reference:$managed\LogLibrary.dll" `
    $aeCs 2>&1
$aeOut | Out-File -LiteralPath $aeLog -Encoding utf8
if ($LASTEXITCODE -ne 0) {
    Get-Content -LiteralPath $aeLog -Encoding utf8 | Select-Object -First 15 | ForEach-Object { Write-Host ("  csc> " + $_) }
    throw "AutoEatDrink compile failed"
}
if (-not (Test-EmbeddedName $aeDll "7_auto_eat_drink.xml")) {
    throw "AutoEatDrink does not embed 7_auto_eat_drink.xml"
}
Copy-Item $aeDll (Join-Path $modDir "7_AutoEatDrink.dll.new") -Force
Write-Host ("staged: 7_AutoEatDrink.dll.new   embeds=7_auto_eat_drink.xml")
