# Build 07-001_AutoBackup.dll (save auto-backup: in-game interval + shutdown).
# PURE ASCII on purpose: Windows PowerShell reads a BOM-less .ps1 as ANSI.
# Assembly identity must stay the BARE name "AutoBackup" (csc derives it from /out file name);
# a ".new" output would pollute it. Staging output is always the bare name, only the DEPLOY path
# may carry the numbered prefix or the ".new" suffix.
$ErrorActionPreference = "Stop"

$game    = "E:\Steam\steamapps\common\7 Days To Die"
$managed = Join-Path $game "7DaysToDie_Data\Managed"
$csc     = "C:\Program Files (x86)\Microsoft Visual Studio\2022\BuildTools\MSBuild\Current\Bin\Roslyn\csc.exe"
# Hard-coded ASCII temp path: $env:TEMP can be empty in some hosts.
$stage   = "C:\Users\Administrator\AppData\Local\Temp\zzz_autobackup_build"

New-Item -ItemType Directory -Force -Path $stage | Out-Null
$src = Join-Path $stage "AutoBackup.cs"
Copy-Item (Join-Path $PSScriptRoot "AutoBackup.cs") $src -Force
$out = Join-Path $stage "AutoBackup.dll"

$refs = @(
    "$managed\mscorlib.dll",
    "$managed\netstandard.dll",
    "$managed\System.dll",
    "$managed\System.Core.dll",
    "$managed\UnityEngine.dll",
    "$managed\UnityEngine.CoreModule.dll",
    "$managed\Assembly-CSharp.dll",
    "$managed\LogLibrary.dll"
)

$a = New-Object System.Collections.Generic.List[string]
$a.Add("/noconfig"); $a.Add("/nostdlib"); $a.Add("/nologo")
$a.Add("/target:library"); $a.Add("/codepage:65001"); $a.Add("/out:$out")
foreach ($r in $refs) { if (Test-Path $r) { $a.Add("/reference:$r") } else { Write-Host "warning: missing $r" } }
$a.Add($src)

& $csc $a.ToArray()
if ($LASTEXITCODE -ne 0) { throw "Compile failed: $LASTEXITCODE" }
if (-not (Test-Path $out)) { throw "no output dll" }

$len = (Get-Item $out).Length
Write-Host ("BUILD OK: " + $len + " bytes; assembly AutoBackup")

$final = Join-Path $game "Mods\ZZZ_XinMod_UL\07-001_AutoBackup.dll"
if (Get-Process 7DaysToDie -ErrorAction SilentlyContinue) {
    Copy-Item $out ($final + ".new") -Force
    Write-Host ("STAGED (game running) -> " + $final + ".new")
} else {
    Copy-Item $out $final -Force
    Write-Host ("DEPLOYED -> " + $final)
}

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
