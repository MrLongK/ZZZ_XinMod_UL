# sync_to_github.ps1 - build mod zip, commit+push source, publish zip as a GitHub Release asset
# usage:  & '<repo>\工具\sync_to_github.ps1'            # full sync (commit + push + release)
#         & '<repo>\工具\sync_to_github.ps1' -NoPush     # local commit only
#         & '<repo>\工具\sync_to_github.ps1' -NoRelease  # commit + push, no release upload
# token: env GH_TOKEN, or the first line of <repo>\_tmp\gh_token.txt (git-ignored)
param(
    [switch]$Quiet,
    [switch]$NoPush,
    [switch]$NoRelease
)

$ErrorActionPreference = 'Continue'
$RepoRoot = Split-Path -Parent $PSScriptRoot
$ProxyUrl = 'http://127.0.0.1:7890'
$Owner = 'MrLongK'
$Repo = 'ZZZ_XinMod_UL'

if (-not (Test-Path (Join-Path $RepoRoot '.git'))) {
    Write-Warning "sync_to_github: $RepoRoot is not a git repo, skipped"
    exit 0
}

$ModDir = 'E:\Steam\steamapps\common\7 Days To Die\Mods\ZZZ_XinMod_UL'
if ($env:STEAM_MODS) { $ModDir = Join-Path $env:STEAM_MODS 'ZZZ_XinMod_UL' }

function Write-Step([string]$Text) { if (-not $Quiet) { Write-Host $Text } }

# ---------- 1. read version ----------
$ModInfo = Join-Path $ModDir 'ModInfo.xml'
if (-not (Test-Path $ModInfo)) {
    Write-Warning "sync_to_github: $ModInfo not found, skip packaging"
    $Version = 'unknown'
} else {
    [xml]$mi = Get-Content -LiteralPath $ModInfo -Encoding UTF8
    $Version = $mi.xml.Version.value
}

# ---------- 2. build release zip into _tmp (never committed) ----------
$ZipPath = $null
if ($Version -ne 'unknown') {
    Add-Type -AssemblyName System.IO.Compression.FileSystem
    $OutDir = Join-Path $RepoRoot '_tmp\release'
    if (-not (Test-Path $OutDir)) { New-Item -ItemType Directory -Path $OutDir -Force | Out-Null }

    $Stage = Join-Path $RepoRoot ('_tmp\_release_stage_' + $Version)
    if (Test-Path $Stage) { Remove-Item -LiteralPath $Stage -Recurse -Force }
    New-Item -ItemType Directory -Path $Stage -Force | Out-Null

    $SkipTop = @('_backup', 'backups', '_tmp', 'Source')
    $SkipExt = @('.log', '.new', '.bak', '.tmp')
    Get-ChildItem -LiteralPath $ModDir -Force | ForEach-Object {
        if ($SkipTop -contains $_.Name) { return }
        if ($_.PSIsContainer) {
            Copy-Item -LiteralPath $_.FullName -Destination (Join-Path $Stage $_.Name) -Recurse -Force
        } else {
            if ($SkipExt -contains $_.Extension) { return }
            if ($_.Name -like '*.v271_hold_*') { return }
            Copy-Item -LiteralPath $_.FullName -Destination (Join-Path $Stage $_.Name) -Force
        }
    }

    $ZipPath = Join-Path $OutDir ('ZZZ_XinMod_UL_v' + $Version + '.zip')
    if (Test-Path $ZipPath) { Remove-Item -LiteralPath $ZipPath -Force }
    [System.IO.Compression.ZipFile]::CreateFromDirectory($Stage, $ZipPath, 'Optimal', $false)
    Remove-Item -LiteralPath $Stage -Recurse -Force
    Write-Step ('zip -> _tmp/release/ZZZ_XinMod_UL_v' + $Version + '.zip (' + [math]::Round((Get-Item $ZipPath).Length/1MB,2) + ' MB)')

    $hashFile = Join-Path $RepoRoot ('_tmp\_release_hash_' + $Version + '.txt')
    $Script:ZipHash = (Get-FileHash -LiteralPath $ZipPath -Algorithm SHA256).Hash
    $prevHash = ''
    if (Test-Path $hashFile) { $prevHash = (Get-Content -LiteralPath $hashFile -Raw).Trim() }
    $Script:ReleaseUnchanged = ($prevHash -eq $Script:ZipHash)
}

# ---------- 3. commit ----------
$Git = 'C:\Program Files\Git\cmd\git.exe'
if (-not (Test-Path $Git)) { $Git = 'git' }
Push-Location $RepoRoot
try {
    $changes = & $Git status --porcelain
    if ($changes) {
        & $Git add -A | Out-Null
        $stamp = Get-Date -Format 'yyyy-MM-dd HH:mm'
        & $Git commit -m ('sync: v' + $Version + ' @ ' + $stamp) | Out-Null
        Write-Step ('committed ' + (($changes | Measure-Object).Count) + ' change(s)')
    } else {
        Write-Step 'no local change'
    }

    # ---------- 4. push ----------
    if (-not $NoPush) {
        & $Git push origin HEAD:main 2>&1 | Out-Null
        if ($LASTEXITCODE -ne 0) {
            Write-Warning "sync_to_github: push failed (exit $LASTEXITCODE); local commit kept, rerun later"
            return
        }
        Write-Step 'pushed origin/main'
    }
} finally {
    Pop-Location
}

# ---------- 5. publish zip as release asset ----------
if ($ReleaseUnchanged) { Write-Step 'release asset unchanged, upload skipped'; exit 0 }
if ($NoRelease -or -not $ZipPath -or $Version -eq 'unknown') { exit 0 }

$Token = $env:GH_TOKEN
if (-not $Token) {
    $TokenFile = Join-Path $RepoRoot '_tmp\gh_token.txt'
    if (Test-Path $TokenFile) { $Token = (Get-Content -LiteralPath $TokenFile -Raw).Trim() }
}
if (-not $Token) {
    Write-Warning 'sync_to_github: no token (GH_TOKEN or _tmp\gh_token.txt), release upload skipped'
    exit 0
}

$ApiHeaders = @{ Authorization = "Bearer $Token"; 'User-Agent' = 'sync_to_github'; Accept = 'application/vnd.github+json' }
$tag = 'v' + $Version
try {
    $rel = Invoke-RestMethod -Uri ("https://api.github.com/repos/$Owner/$Repo/releases/tags/" + $tag) -Headers $ApiHeaders -Proxy $ProxyUrl -ErrorAction Stop
} catch { $rel = $null }

if (-not $rel) {
    $payload = @{ tag_name = $tag; name = ('ZZZ_XinMod_UL ' + $tag); body = 'source + packaged build, auto-published by sync_to_github.ps1'; draft = $false; prerelease = $false } | ConvertTo-Json
    try {
        $rel = Invoke-RestMethod -Method Post -Uri ("https://api.github.com/repos/$Owner/$Repo/releases") -Headers $ApiHeaders -Body $payload -ContentType 'application/json' -Proxy $ProxyUrl -ErrorAction Stop
        Write-Step ('release created ' + $tag)
    } catch {
        Write-Warning ('sync_to_github: create release failed - ' + $_.Exception.Message)
        exit 0
    }
}

$assetName = 'ZZZ_XinMod_UL_v' + $Version + '.zip'
foreach ($a in @($rel.assets)) {
    if ($a.name -eq $assetName) {
        try { Invoke-RestMethod -Method Delete -Uri ("https://api.github.com/repos/$Owner/$Repo/releases/assets/" + $a.id) -Headers $ApiHeaders -Proxy $ProxyUrl -ErrorAction Stop } catch {}
    }
}

$uploadUrl = ($rel.upload_url -replace '\{.*?\}', '') + '?name=' + [uri]::EscapeDataString($assetName)
try {
    Invoke-RestMethod -Method Post -Uri $uploadUrl -Headers @{ Authorization = "Bearer $Token"; 'User-Agent' = 'sync_to_github' } -InFile $ZipPath -ContentType 'application/zip' -Proxy $ProxyUrl -ErrorAction Stop | Out-Null
    Set-Content -LiteralPath $hashFile -Value $Script:ZipHash -Encoding ASCII
    Write-Step ('release asset uploaded ' + $assetName)
} catch {
    Write-Warning ('sync_to_github: upload asset failed - ' + $_.Exception.Message)
}
exit 0
