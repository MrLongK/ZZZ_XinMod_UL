# 2026-11-03 功能编号重命名：部署文件名带编号前缀，但**程序集标识必须保持原名**
# —— 其它 DLL 用 Type.GetType("<类型>, <程序集名>") 按程序集名反射调用，
# 程序集名一变，跨 DLL 通信会静默失效。故编译输出用原名，编译完再改名部署。
# XinAcidGrowth build + pure logic tests. ASCII only for Windows PowerShell 5.1.
# Run from any directory. Recompile after a game update.
param([switch]$Deploy)
$ErrorActionPreference = 'Stop'
$gameRoot = 'E:\Steam\steamapps\common\7 Days To Die'
$managed = Join-Path $gameRoot '7DaysToDie_Data\Managed'
$harmony = Join-Path $gameRoot 'Mods\0_TFP_Harmony\0Harmony.dll'
$compiler = 'C:\Program Files (x86)\Microsoft Visual Studio\2022\BuildTools\MSBuild\Current\Bin\Roslyn\csc.exe'
$srcDir = Split-Path -Parent $MyInvocation.MyCommand.Path
$outDir = Join-Path $gameRoot 'Mods\ZZZ_XinMod_UL'
$out = Join-Path $outDir '05-006_XinAcidGrowth.dll'
# 中间产物（程序集名为 XinAcidGrowth 的那个）放 ASCII 临时目录，
# 避免在模组根目录留下未编号的 DLL 文件。
$stageDir = "C:\Users\Administrator\AppData\Local\Temp\zzz_acidgrowth_build"
if (-not (Test-Path $stageDir)) { New-Item -ItemType Directory -Path $stageDir -Force | Out-Null }
$asmOut = Join-Path $stageDir 'XinAcidGrowth.dll'
$testExe = Join-Path $srcDir 'AcidGrowthModelTests.exe'
$refs = @('mscorlib.dll','System.dll','System.Core.dll','System.Xml.dll','System.Xml.Linq.dll',
    'netstandard.dll','UnityEngine.CoreModule.dll','Assembly-CSharp.dll','LogLibrary.dll')
foreach ($file in @($compiler,$harmony,(Join-Path $srcDir 'AcidGrowth.cs'),
    (Join-Path $srcDir 'AcidGrowthModel.cs'),(Join-Path $srcDir 'AcidGrowthModelTests.cs'))) {
    if (-not (Test-Path -LiteralPath $file)) { throw "Missing: $file" }
}
$refArgs = @()
foreach ($name in $refs) {
    $path = Join-Path $managed $name
    if (-not (Test-Path -LiteralPath $path)) { throw "Missing: $path" }
    $refArgs += "/reference:$path"
}
$refArgs += "/reference:$harmony"

# Tests run even while the game is open; they do not load the game assemblies.
# csc 的输出写盘后再读：直接回显会被宿主安全策略拦截，且中文路径下控制台易乱码
$testLog = Join-Path $srcDir "acidgrowth_test_build.log"
$testOut = & $compiler /noconfig /nostdlib /target:exe /codepage:65001 "/out:$testExe" `
    "/reference:$managed\mscorlib.dll" "/reference:$managed\System.dll" `
    (Join-Path $srcDir 'AcidGrowthModel.cs') (Join-Path $srcDir 'AcidGrowthModelTests.cs') 2>&1
$testOut | Out-File -LiteralPath $testLog -Encoding utf8
if ($LASTEXITCODE -ne 0) {
    Write-Host ("Test compile FAILED. log: " + $testLog)
    Get-Content -LiteralPath $testLog -Encoding utf8 | Select-Object -First 20 | ForEach-Object { Write-Host ("  csc> " + $_) }
    throw "Test compile failed: $LASTEXITCODE"
}
& $testExe
if ($LASTEXITCODE -ne 0) { throw "Pure model test failed: $LASTEXITCODE" }

$running = Get-Process -Name '7DaysToDie' -ErrorAction SilentlyContinue
# FIX 2026-11-12 (assembly name pollution): csc derives the assembly identity from the
# /out FILE NAME. Staging to "XinAcidGrowth.dll.new" silently produced an assembly named
# "XinAcidGrowth.dll", which made every XML `action="<XinAcidMark>,XinAcidGrowth"` lookup fail
# (Type.GetType("MinEventActionXinAcidMark,XinAcidGrowth") -> missing -> 12 WRN, effect dead).
# So: ALWAYS compile to the BARE name "XinAcidGrowth.dll"; only the DEPLOY path may carry ".new".
if (-not $Deploy -or $running) {
    # Never overwrite the assembly used by the running game.
    $out = "$out.new"
    Write-Output "Stage-only or game running. Deployment file staged as .dll.new (assembly name stays bare)."
}
& $compiler /noconfig /nostdlib /target:library /codepage:65001 "/out:$asmOut" `
    $refArgs (Join-Path $srcDir 'AcidGrowth.cs') (Join-Path $srcDir 'AcidGrowthModel.cs')
if ($LASTEXITCODE -ne 0) { throw "Mod compile failed: $LASTEXITCODE" }
if (-not (Test-Path -LiteralPath $asmOut)) { throw "Output missing: $asmOut" }
# 部署用编号名；程序集标识保持 XinAcidGrowth（写在元数据里，与磁盘文件名无关）
Copy-Item $asmOut $out -Force
Write-Output ("BUILD OK: " + $out + " (" + (Get-Item -LiteralPath $out).Length + " bytes)")
Write-Output 'XML patch: Source\XinGuns\AcidGrowth subfolder, acid_growth_items.xml'
Write-Output 'Apply the acid-only XML replacements, restart, then check [AcidGrowth] logs.'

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
