$ErrorActionPreference = 'Stop'
$gameRoot = "E:\Steam\steamapps\common\7 Days To Die"
$managed  = "$gameRoot\7DaysToDie_Data\Managed"
$harmony  = "$gameRoot\Mods\0_TFP_Harmony\0Harmony.dll"
$csc      = "C:\Program Files (x86)\Microsoft Visual Studio\2022\BuildTools\MSBuild\Current\Bin\Roslyn\csc.exe"
$srcDir   = $PSScriptRoot
$outDir   = Join-Path $gameRoot 'Mods\ZZZ_XinMod_UL'
$out      = Join-Path $outDir '09-001_XinSaveMetaGuard.dll'
$stage = "C:\Users\Administrator\AppData\Local\Temp\zzz_metaguard_build"
if (Test-Path $stage) { Remove-Item $stage -Recurse -Force }
New-Item -ItemType Directory -Path $stage -Force | Out-Null
$src  = Join-Path $stage 'XinSaveMetaGuard.cs'
Copy-Item (Join-Path $srcDir 'XinSaveMetaGuard.cs') $src -Force
$asmOut = Join-Path $stage 'XinSaveMetaGuard.dll'
$running = Get-Process 7DaysToDie -ErrorAction SilentlyContinue
if ($running) { $out = "$out.new"; Write-Output 'WARN: game running; output -> .dll.new' }
& $csc /noconfig /nostdlib /target:library /codepage:65001 /optimize `
    "/out:$asmOut" `
    "/reference:$managed\mscorlib.dll" `
    "/reference:$managed\System.dll" `
    "/reference:$managed\System.Core.dll" `
    "/reference:$managed\netstandard.dll" `
    "/reference:$managed\UnityEngine.dll" `
    "/reference:$managed\UnityEngine.CoreModule.dll" `
    "/reference:$harmony" `
    "/reference:$managed\Assembly-CSharp.dll" `
    "/reference:$managed\LogLibrary.dll" `
    $src
if (-not (Test-Path $asmOut)) { throw 'compile failed' }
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
