# 构建 XinScopeNV.unity3d（包含 Xin/ScopeNvComposite 着色器）
# 前置：安装 Unity 2022.3.x（与游戏一致，本机当前未装 Editor）
# 用法：powershell -ExecutionPolicy Bypass -File build_bundle.ps1 -UnityExe "C:\Program Files\Unity\Hub\Editor\2022.3.62f2\Editor\Unity.exe"
param([Parameter(Mandatory=$true)][string]$UnityExe)

$ErrorActionPreference = "Stop"
$here   = $PSScriptRoot
$outDir = "E:\Steam\steamapps\common\7 Days To Die\Mods\ZZZ_XinMod_UL"
$proj   = "C:\Users\Administrator\AppData\Local\Temp\zzz_scopenv_bundleproj"

if (-not (Test-Path $UnityExe)) { Write-Host "Unity not found: $UnityExe"; exit 1 }
if (Test-Path $proj) { Remove-Item $proj -Recurse -Force }
New-Item -ItemType Directory -Force -Path "$proj\Assets\Shaders", "$proj\Assets\Editor", $outDir | Out-Null
Copy-Item -LiteralPath (Join-Path $here "XinScopeNvComposite.shader") -Destination "$proj\Assets\Shaders\XinScopeNvComposite.shader" -Force

$builder = @'
using UnityEditor;
using UnityEngine;
public class XinScopeNvBundleBuilder
{
    [MenuItem("Xin/Build ScopeNv Bundle")]
    public static void Build()
    {
        var shader = AssetDatabase.LoadAssetAtPath<Shader>("Assets/Shaders/XinScopeNvComposite.shader");
        if (shader == null) { Debug.LogError("shader missing"); EditorApplication.Exit(2); return; }
        var ab = new AssetBundleBuild {
            assetBundleName = "XinScopeNV.unity3d",
            assetNames = new[] { "Assets/Shaders/XinScopeNvComposite.shader" }
        };
        var report = BuildPipeline.BuildAssetBundles("Assets/../BundleOut", new[] { ab },
            BuildAssetBundleOptions.UncompressedAssetBundle, BuildTarget.StandaloneWindows64);
        Debug.Log("bundle built: " + (report == null ? "FAILED" : "OK"));
        EditorApplication.Exit(report == null ? 3 : 0);
    }
}
'@
Set-Content -LiteralPath "$proj\Assets\Editor\XinScopeNvBundleBuilder.cs" -Value $builder -Encoding UTF8

& $UnityExe -batchmode -quit -nographics -projectPath $proj -executeMethod XinScopeNvBundleBuilder.Build -logFile "$proj\build.log"
if ($LASTEXITCODE -ne 0) { Write-Host "Unity build failed, see $proj\build.log"; exit 1 }
Copy-Item -LiteralPath "$proj\BundleOut\XinScopeNV.unity3d" -Destination (Join-Path $outDir "XinScopeNV.unity3d") -Force
Write-Host ("OK -> " + (Join-Path $outDir "XinScopeNV.unity3d"))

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
