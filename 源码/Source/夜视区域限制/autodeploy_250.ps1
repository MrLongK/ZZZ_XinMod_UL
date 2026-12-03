# Autodeploy XinScopeNV 2.5.0 to BOTH plugin locations after 7DaysToDie.exe exits.
# Pure ASCII on purpose: Windows PowerShell reads BOM-less .ps1 as ANSI.
# Why both: BepInEx logs "Skipping [XinScopeNV] because a newer version exists", i.e. two copies
# of the same assembly are discovered (BepInEx\plugins and Mods\ZZZ_XinMod_UL\plugins). Keep them equal.
$ErrorActionPreference = "Continue"
$Game = "E:\Steam\steamapps\common\7 Days To Die"
$Targets = @(
    (Join-Path $Game "BepInEx\plugins\04-009_XinScopeNV.dll"),
    (Join-Path $Game "Mods\ZZZ_XinMod_UL\plugins\04-009_XinScopeNV.dll")
)
$Log = "C:\Users\Administrator\AppData\Local\Temp\scopenv_deploy_250.log"

while (Get-Process -Name "7DaysToDie" -ErrorAction SilentlyContinue) { Start-Sleep -Seconds 3 }

Add-Content -LiteralPath $Log -Value ("[" + (Get-Date -Format "yyyy-MM-dd HH:mm:ss") + "] game exited, deploying 2.5.0")
foreach ($dll in $Targets) {
    $new = $dll + ".new"
    if (-not (Test-Path $new)) { Add-Content -LiteralPath $Log -Value ("  no .new: " + $dll); continue }
    if (Test-Path $dll) {
        $bak = $dll + ".bak_" + (Get-Date -Format "yyyyMMdd_HHmmss")
        Copy-Item -LiteralPath $dll -Destination $bak -Force
        Add-Content -LiteralPath $Log -Value ("  backup -> " + $bak)
    }
    Copy-Item -LiteralPath $new -Destination $dll -Force
    Remove-Item -LiteralPath $new -Force
    Add-Content -LiteralPath $Log -Value ("  deployed " + $dll)
}
Add-Content -LiteralPath $Log -Value "done"
