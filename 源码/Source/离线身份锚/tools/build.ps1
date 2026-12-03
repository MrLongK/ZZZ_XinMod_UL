<#
  XinOfflineIdentity build script -- 7 Days to Die V2.x (BepInEx plugin form)

  Purpose: anchor the local player identity to the old EOS PUID so that
  disabling the EOS cross platform (platform.cfg crossplatform=None) does not
  change save-game player ids (Player\EOS_<puid>.ttp, players.xml, land claims).

  Usage:
    powershell -NoProfile -ExecutionPolicy Bypass -File build.ps1
    powershell -NoProfile -ExecutionPolicy Bypass -File build.ps1 -Install

  ASCII-only on purpose: Windows PowerShell 5.1 reads a BOM-less .ps1 as ANSI,
  Chinese text lives in the .cs / .xml files which are UTF-8 + -codepage:65001.
#>
param(
    [string]$GameDir = "E:\Steam\steamapps\common\7 Days To Die",
    [string]$PluginDirName = "ZZZ_离线身份锚",
    [string]$ModFolder = "ZZZ_XinMod_UL",
    [string]$ConfigName = "8_platform_offline.xml",
    [string]$Puid = "",
    [switch]$Install
)

$ErrorActionPreference = "Stop"
$tools = Split-Path -Parent $MyInvocation.MyCommand.Path
$proj = Split-Path -Parent $tools
$buildDir = "C:\Users\Administrator\AppData\Local\Temp\zzz_offline_identity_build"

if (-not (Test-Path (Join-Path $GameDir "7DaysToDie.exe"))) { throw "Game not found: $GameDir" }
$managed = Join-Path $GameDir "7DaysToDie_Data\Managed"
$bepInExCore = Join-Path $GameDir "BepInEx\core"

$csc = "C:\Windows\Microsoft.NET\Framework64\v4.0.30319\csc.exe"
if (-not (Test-Path $csc)) { $csc = "C:\Windows\Microsoft.NET\Framework\v4.0.30319\csc.exe" }
if (-not (Test-Path $csc)) { $csc = "C:\Program Files (x86)\Microsoft Visual Studio\2022\BuildTools\MSBuild\Current\Bin\Roslyn\csc.exe" }
if (-not (Test-Path $csc)) { throw "csc.exe not found" }

if (-not (Test-Path $buildDir)) { New-Item -ItemType Directory -Force -Path $buildDir | Out-Null }

# ---------------------------------------------------------------- config template
# The compile step below doubles as the API pre-check: the source references
# PlatformManager, UserIdentifierEos and PlatformUserIdentifierAbs directly, so a
# renamed member in a future game build fails the compile instead of failing at runtime.
$cfgSrc = Join-Path $proj ("Config\" + $ConfigName)
if (-not (Test-Path $cfgSrc)) { throw "Missing config template: $cfgSrc" }

# ---------------------------------------------------------------- compile
$dllRefs = @(
    (Join-Path $managed "mscorlib.dll"),
    (Join-Path $managed "netstandard.dll"),
    (Join-Path $managed "System.dll"),
    (Join-Path $managed "System.Core.dll"),
    (Join-Path $managed "System.Xml.dll"),
    (Join-Path $managed "Assembly-CSharp.dll"),
    # UserIdentifierEos lives in a namespace that also declares Epic.OnlineServices.ProductUserId,
    # so the EOS binding assembly has to be referenced even though we never touch the SDK at runtime.
    (Join-Path $managed "EOS.dll"),
    (Join-Path $managed "LogLibrary.dll"),
    (Join-Path $managed "UnityEngine.dll"),
    (Join-Path $managed "UnityEngine.CoreModule.dll"),
    (Join-Path $bepInExCore "BepInEx.dll"),
    (Join-Path $bepInExCore "0Harmony.dll")
)
foreach ($r in $dllRefs) { if (-not (Test-Path $r)) { throw "Missing reference: $r" } }

$dll = Join-Path $buildDir "XinOfflineIdentity.dll"
if (Test-Path $dll) { Remove-Item $dll -Force }

$src = Join-Path $proj "src\OfflineIdentityPlugin.cs"
if (-not (Test-Path $src)) { throw "Missing source: $src" }

$cscArgs = @("-target:library", "-out:$dll", "-nostdlib", "-noconfig", "-optimize+", "-nologo", "-codepage:65001")
foreach ($r in $dllRefs) { $cscArgs += "-r:$r" }
$cscArgs += $src

Write-Host "Game dir : $GameDir"
Write-Host "Project  : $proj"
Write-Host ""
Write-Host "Compiling XinOfflineIdentity.dll ..."
& $csc @cscArgs
if ($LASTEXITCODE -ne 0) { throw "Compile failed (exit $LASTEXITCODE)" }
Write-Host ("OK: {0} ({1} bytes)" -f $dll, (Get-Item $dll).Length)

# ---------------------------------------------------------------- install
if ($Install) {
    $pluginTarget = Join-Path $GameDir ("BepInEx\plugins\" + $PluginDirName)
    if (-not (Test-Path $pluginTarget)) { New-Item -ItemType Directory -Force -Path $pluginTarget | Out-Null }

    $running = Get-Process -Name "7DaysToDie" -ErrorAction SilentlyContinue
    if ($running) {
        # DLL locked by a running game -> stage .dll.new next to it, do not fail the build.
        Copy-Item $dll (Join-Path $pluginTarget "XinOfflineIdentity.dll.new") -Force
        Write-Host "Game is running: staged XinOfflineIdentity.dll.new under $pluginTarget"
        Write-Host "Restart the game (or close it) to let the new DLL take effect."
    } else {
        Copy-Item $dll (Join-Path $pluginTarget "XinOfflineIdentity.dll") -Force
        Write-Host "Installed plugin: $pluginTarget\XinOfflineIdentity.dll"
    }

    $cfgTargetDir = Join-Path $GameDir ("Mods\" + $ModFolder + "\Config")
    if (-not (Test-Path $cfgTargetDir)) { throw "Missing mod config dir: $cfgTargetDir" }
    $cfgTarget = Join-Path $cfgTargetDir $ConfigName
    if (Test-Path $cfgTarget) {
        Write-Host "Config exists, left untouched: $cfgTarget"
    } else {
        $cfgText = Get-Content -Path $cfgSrc -Raw -Encoding UTF8
        if ($Puid -ne "") { $cfgText = $cfgText -replace 'puid=""', ('puid="' + $Puid + '"') }
        Set-Content -Path $cfgTarget -Value $cfgText -Encoding UTF8
        Write-Host "Installed config: $cfgTarget"
    }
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
