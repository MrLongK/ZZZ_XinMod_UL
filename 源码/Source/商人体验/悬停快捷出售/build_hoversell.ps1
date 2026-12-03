# ZZZ_XinMod_UL · 商人悬停长按自动出售（03-008 XinTraderHoverSell）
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

# ==== GitHub auto-sync hook (5.1 safe, ASCII only) ====
try {
    $syncScript = $null
    $probe = $PSScriptRoot
    while ($probe -and -not $syncScript) {
        $direct = Join-Path $probe 'sync_to_github.ps1'
        if (Test-Path -LiteralPath $direct) { $syncScript = $direct } else {
            $hit = Get-ChildItem -LiteralPath $probe -Directory -ErrorAction SilentlyContinue |
                ForEach-Object { Join-Path $_.FullName 'sync_to_github.ps1' } |
                Where-Object { Test-Path -LiteralPath $_ } |
                Select-Object -First 1
            if ($hit) { $syncScript = $hit }
        }
        $probe = [System.IO.Path]::GetDirectoryName($probe)
    }
    if ($syncScript) { & $syncScript -Quiet }
} catch { Write-Warning ('github sync skipped: ' + $_.Exception.Message) }
