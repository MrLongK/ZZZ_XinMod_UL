# 一次性脚本：游戏运行期间，为商人两个模块产出 .dll.new 暂存件。
# 原因：build_traderoverhaul.ps1 / build_traderquicksell.ps1 自带「游戏运行时拒绝构建」保护，
# 但本次实机验证发现它们的程序集标识带 .dll 后缀，必须趁本次一并修好，
# 否则用户退出游戏后还要手动再跑一遍构建脚本。
#
# 编译参数与原脚本保持一致；/out: 用纯 ASCII 临时目录下的「原名.dll」，
# 保证程序集标识是 TraderOverhaul / TraderQuickSell（不带 .dll）。

$ErrorActionPreference = "Stop"

$gameRoot = "E:\Steam\steamapps\common\7 Days To Die"
$managed  = Join-Path $gameRoot "7DaysToDie_Data\Managed"
$harmony  = Join-Path $gameRoot "Mods\0_TFP_Harmony\0Harmony.dll"
$compiler = "C:\Program Files (x86)\Microsoft Visual Studio\2022\BuildTools\MSBuild\Current\Bin\Roslyn\csc.exe"
$modDir   = Join-Path $gameRoot "Mods\ZZZ_XinMod_UL"
$srcRoot  = Join-Path $modDir "Source"

$jobs = @(
    @{ Asm = "TraderOverhaul";  Deploy = "3_TraderOverhaul.dll";  Keyword = "TraderOverhaul.cs" },
    @{ Asm = "TraderQuickSell"; Deploy = "3_TraderQuickSell.dll"; Keyword = "TraderQuickSell.cs" }
)

foreach ($j in $jobs) {
    $stage = "C:\Users\Administrator\AppData\Local\Temp\zzz_$($j.Asm)_build"
    if (Test-Path $stage) { Remove-Item $stage -Recurse -Force }
    New-Item -ItemType Directory -Path $stage -Force | Out-Null

    # 按源文件定位分区（目录已按功能编号改名，不写中文路径字面量）
    $srcFile = Get-ChildItem -Path $srcRoot -Directory -ErrorAction SilentlyContinue |
        ForEach-Object { Get-ChildItem -Path $_.FullName -Filter $j.Keyword -Recurse -ErrorAction SilentlyContinue } |
        Select-Object -First 1
    if (-not $srcFile) { throw "source not found: $($j.Keyword)" }

    $src = Join-Path $stage $j.Keyword
    Copy-Item $srcFile.FullName $src -Force

    $outDll = Join-Path $stage ($j.Asm + ".dll")
    $log    = Join-Path $stage "build.log"
    $buildOut = & $compiler /noconfig /nostdlib /target:library "/out:$outDll" `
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
        $src 2>&1
    $buildOut | Out-File -LiteralPath $log -Encoding utf8
    if ($LASTEXITCODE -ne 0) {
        Get-Content -LiteralPath $log -Encoding utf8 | Select-Object -First 15 | ForEach-Object { Write-Host ("  csc> " + $_) }
        throw "compile failed: $($j.Asm)"
    }

    # 只把产物留在暂存目录并打印路径：程序集标识由**外部**独立校验后再暂存为 .new
    # （AssemblyName.GetAssemblyName 在本脚本上下文下偶发返回 null，不可靠）
    Write-Host ("built: " + $outDll + "   (" + (Get-Item $outDll).Length + " B)")
    Write-Host ("  expect assembly name = " + $j.Asm)
}
