# -*- coding: utf-8 -*-
"""写出 03-008 XinTraderHoverSell 的构建脚本与 cfg（均 UTF-8 带 BOM / CRLF）。"""
import io, os, sys

WS = r"D:\我的资料\Agent工作区\七日杀MOD制作工作区"
SRC = os.path.join(WS, "Source", "商人体验", "悬停快捷出售")
CFG_DIR = os.path.join(r"E:\Steam\steamapps\common\7 Days To Die\Mods\ZZZ_XinMod_UL")

BUILD = r'''# ZZZ_XinMod_UL · 商人悬停长按自动出售（03-008 XinTraderHoverSell）
# 用法（PowerShell）：Set-ExecutionPolicy -Scope Process -ExecutionPolicy Bypass -Force
#                    & "<本文件完整路径>"
# 也可在 MSYS2/bash 里直接调用 csc（本脚本的 -选项 写法两边都成立）。
$ErrorActionPreference = 'Stop'

$gameRoot = "E:\Steam\steamapps\common\7 Days To Die"
$modDir   = Join-Path $gameRoot "Mods\ZZZ_XinMod_UL"
$managed  = Join-Path $gameRoot "7DaysToDie_Data\Managed"
$harmony  = Join-Path $gameRoot "Mods\0_TFP_Harmony\0Harmony.dll"
$csc      = "C:\Program Files (x86)\Microsoft Visual Studio\2022\BuildTools\MSBuild\Current\Bin\Roslyn\csc.exe"

# staging 目录必须是纯 ASCII 路径，产物必须用裸名 XinTraderHoverSell.dll
$stage = Join-Path $env:TEMP "xin_hoversell_build"
if (Test-Path $stage) { Remove-Item $stage -Recurse -Force }
New-Item -ItemType Directory -Path $stage -Force | Out-Null
$src    = Join-Path $stage "XinTraderHoverSell.cs"
$asmOut = Join-Path $stage "XinTraderHoverSell.dll"
Copy-Item (Join-Path $PSScriptRoot "XinTraderHoverSell.cs") $src -Force

& $csc -noconfig -nostdlib -target:library -codepage:65001 -optimize `
    "-out:$asmOut" `
    "-reference:$managed\mscorlib.dll" `
    "-reference:$managed\System.dll" `
    "-reference:$managed\System.Core.dll" `
    "-reference:$managed\netstandard.dll" `
    "-reference:$managed\UnityEngine.dll" `
    "-reference:$managed\UnityEngine.CoreModule.dll" `
    "-reference:$managed\UnityEngine.InputLegacyModule.dll" `
    "-reference:$managed\Assembly-CSharp.dll" `
    "-reference:$harmony" `
    "-reference:$managed\LogLibrary.dll" `
    $src
if (-not (Test-Path $asmOut)) { throw 'compile failed: 产物不存在' }

$out = Join-Path $modDir "03-008_XinTraderHoverSell.dll"
$running = Get-Process 7DaysToDie -ErrorAction SilentlyContinue
if ($running) {
    $out = "$out.new"
    Write-Output "WARN: 7DaysToDie.exe 正在运行 -> 产物暂存为 .dll.new，等游戏退出后再覆盖"
}
Copy-Item $asmOut $out -Force
Write-Output "built: $out"
Get-Item $out | Select-Object Length, LastWriteTime
'''

CFG = r'''# ZZZ_XinMod_UL · 商人悬停长按自动出售（03-008 XinTraderHoverSell）v1.0.0
# 只在「商人交易界面打开时」生效；其他界面/场景按下同一热键不会有任何动作。
# 改完保存文件，重启游戏生效（读取时按 UTF-8 解析，本文件带 BOM）。
# 用法：长按热键达到「长按秒数」→ 进入悬停自动出售模式；鼠标划到背包/腰带里哪个可卖格，
#       就把那一格整堆卖掉（每「出售间隔秒」最多成交一格）；松手立即退出模式。
# 短按（不足「长按秒数」）完全保持原版行为：卖的是你点选的那一格。

# true=启用整个功能；false=补丁挂着但一次都不会触发（纯原版行为）。范围：true / false
开启=true

# 长按热键。单个按键直接写键名（A / B / F / Space / Mouse0…）；组合键用 + 连接（Alt+A / Ctrl+Shift+B）。
# 说明：Unity 的 Input.GetKey 探不到「组合键字符串」，本模组是自己按 + 拆成修饰键+主键分别判定，
#       所以随意写组合键都能生效。默认 A。
热键=A

# 长按判定阈值（秒）。按住不足这个时长＝短按＝原版行为。范围：0.10 ~ 3.00，默认 0.4
长按秒数=0.4

# 悬停模式下的出售节奏（秒）：每隔这么久对「当前悬停格」尝试成交一次。范围：0.05 ~ 2.00，默认 0.12
# 调大＝滑过时更不容易误卖；调小＝清包更快。
出售间隔秒=0.12

# true=划到哪格就把该格整堆卖掉（清空整格）；false=按商人界面左侧计数框里的数量卖。
整堆出售=true

# true=跳过玩家手动锁定/收藏的槽（锁定槽不卖）；false=连锁定槽一起卖。默认 true
跳过锁定=true

# true=跳过腰带上「正在手持」的那一格；false=手持中的也卖。默认 true
# （穿戴槽属于 Equipment 位置，本来就不在可卖范围，无需单独开关）
跳过手持=true

# true=每卖出一格打一行活动日志（排查用）；false=只保留加载行/生效行。
# 建议日常 false，排查问题时临时 true。
调试日志=true
'''

def write_bom(path, text):
    data = text.replace("\n", "\r\n").encode("utf-8")
    with open(path, "wb") as f:
        f.write(b"\xef\xbb\xbf")
        f.write(data)
    print("WROTE", path, len(data) + 3, "bytes")

write_bom(os.path.join(SRC, "build_hoversell.ps1"), BUILD)
write_bom(os.path.join(CFG_DIR, "3_trader_hoversell.cfg"), CFG)
