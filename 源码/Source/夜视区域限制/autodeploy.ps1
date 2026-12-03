# Autodeploy 04-009_XinScopeNV.dll after 7DaysToDie.exe exits.
# Pure ASCII on purpose: Windows PowerShell reads BOM-less .ps1 as ANSI.
$ErrorActionPreference = "Stop"
$Plugins = "E:\Steam\steamapps\common\7 Days To Die\BepInEx\plugins"
$Dll     = Join-Path $Plugins "04-009_XinScopeNV.dll"
$New     = Join-Path $Plugins "04-009_XinScopeNV.dll.new"
$Log     = "D:\我的资料\Agent工作区\七日杀MOD制作工作区\backups\_autodeploy_scopenv.log"

while (Get-Process -Name "7DaysToDie" -ErrorAction SilentlyContinue) { Start-Sleep -Seconds 3 }

Add-Content -LiteralPath $Log -Value ("[" + (Get-Date -Format "yyyy-MM-dd HH:mm:ss") + "] game exited, deploying")
if (Test-Path $Dll) {
    $bak = $Dll + ".bak_" + (Get-Date -Format "yyyyMMdd_HHmmss")
    Copy-Item -LiteralPath $Dll -Destination $bak -Force
    Add-Content -LiteralPath $Log -Value ("  backup -> " + $bak)
}
if (Test-Path $New) {
    Copy-Item -LiteralPath $New -Destination $Dll -Force
    Remove-Item -LiteralPath $New -Force
    Add-Content -LiteralPath $Log -Value ("  deployed " + $Dll)
} else {
    Add-Content -LiteralPath $Log -Value "  no .new file found, nothing deployed"
}
