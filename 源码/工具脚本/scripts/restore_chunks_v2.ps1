# Restore remaining chunks: 13 from new error_backup + 8 from Oct6 backup
$saveDir = "C:\Users\Administrator\AppData\Roaming\7DaysToDie\UndeadLegacy\Saves\Mahude Valley\My Game\Region"
$backupDir = "C:\Users\Administrator\Documents\deepseek-harness\七日杀MOD处理工作区\存档备份_20261024_损坏修复前"
$oct6bak = Join-Path $backupDir "Region\r.-4.2.7rg.backup_20261006_173352.bak"

# region 坐标映射
function Get-RegionFile([int]$cX, [int]$cZ) {
  $rX = [Math]::Floor($cX / 32.0)
  $rZ = [Math]::Floor($cZ / 32.0)
  return (Join-Path $saveDir ("r.{0}.{1}.7rg" -f $rX, $rZ)), $rX, $rZ
}

function Get-TableOffset([int]$cX, [int]$cZ) {
  $num = $cX % 32; $num2 = $cZ % 32
  if ($cX -lt 0) { $num += 31 }
  if ($cZ -lt 0) { $num2 += 31 }
  return 4 * ($num + $num2 * 32)
}

function Compress-Deflate([byte[]]$data) {
  $ms = New-Object System.IO.MemoryStream
  $ds = New-Object System.IO.Compression.DeflateStream($ms, [System.IO.Compression.CompressionLevel]::Optimal, $true)
  $ds.Write($data, 0, $data.Length)
  $ds.Close()
  return $ms.ToArray()
}

# 备份当前 region 文件
$oct6 = [System.IO.File]::ReadAllBytes($oct6bak)

# 13 个新 error_backup chunk（用 .uncomp.bak 重压缩）
$newChunks = @(
  @(-123,68),@(-123,73),@(-124,72),@(-124,73),@(-125,70),@(-126,70),@(-126,71),
  @(-127,70),@(-127,71),@(-128,70),@(-128,71),@(-129,76),@(-130,70)
)

# 8 个从 10月6日备份恢复的 chunk
$oldChunks = @(
  @(-127,66),@(-119,66),@(-127,72),@(-127,73),@(-127,74),@(-128,72),@(-128,73),@(-128,74)
)

$done = 0

# 先处理 13 个新 chunk
foreach ($c in $newChunks) {
  $cX = $c[0]; $cZ = $c[1]
  $regionFile, $rX, $rZ = Get-RegionFile $cX $cZ
  $uncompFile = Join-Path $saveDir ("error_backup_{0}_{1}.uncomp.bak" -f $cX, $cZ)
  if (-not (Test-Path $uncompFile)) { Write-Host ("chunk({0},{1}): uncomp.bak missing SKIP" -f $cX,$cZ); continue }
  $uncomp = [System.IO.File]::ReadAllBytes($uncompFile)
  $deflate = Compress-Deflate $uncomp
  $chunkData = New-Object byte[] (8 + $deflate.Length)
  $chunkData[0] = 0x74; $chunkData[1] = 0x74; $chunkData[2] = 0x63; $chunkData[3] = 0x00
  $chunkData[4] = 0x2F; $chunkData[5] = 0x00; $chunkData[6] = 0x00; $chunkData[7] = 0x00
  [Array]::Copy($deflate, 0, $chunkData, 8, $deflate.Length)

  $bytes = [System.IO.File]::ReadAllBytes($regionFile)
  $tableOff = Get-TableOffset $cX $cZ
  $sectorOffset = [BitConverter]::ToInt16($bytes, 4096 + $tableOff)
  if ($sectorOffset -le 0) { Write-Host ("chunk({0},{1}): sector=0 SKIP" -f $cX,$cZ); continue }
  $dataPos = $sectorOffset * 4096
  $dataLength = $chunkData.Length
  $dl = [BitConverter]::GetBytes([int]$dataLength)
  [Array]::Copy($dl, 0, $bytes, $dataPos, 4)
  # 12 字节头清零
  for ($i = 0; $i -lt 12; $i++) { $bytes[$dataPos + 4 + $i] = 0 }
  [Array]::Copy($chunkData, 0, $bytes, $dataPos + 16, $dataLength)
  [System.IO.File]::WriteAllBytes($regionFile, $bytes)
  $done++
  Write-Host ("NEW chunk({0,4},{1,2}) region({2},{3}) sector={4} dlen={5} OK" -f $cX,$cZ,$rX,$rZ,$sectorOffset,$dataLength)
}

# 处理 8 个从 10月6日备份恢复的 chunk
foreach ($c in $oldChunks) {
  $cX = $c[0]; $cZ = $c[1]
  $regionFile, $rX, $rZ = Get-RegionFile $cX $cZ
  # 从 10月6日备份提取 chunk 数据
  $oct6TableOff = Get-TableOffset $cX $cZ
  $oct6Sector = [BitConverter]::ToInt16($oct6, 4096 + $oct6TableOff)
  if ($oct6Sector -le 0) { Write-Host ("chunk({0},{1}): not in Oct6 backup SKIP" -f $cX,$cZ); continue }
  $oct6Pos = $oct6Sector * 4096
  $oct6Dlen = [BitConverter]::ToInt32($oct6, $oct6Pos)
  $oct6Magic = [Text.Encoding]::ASCII.GetString($oct6, $oct6Pos + 16, 3)
  if ($oct6Magic -ne "ttc") { Write-Host ("chunk({0},{1}): Oct6 magic bad SKIP" -f $cX,$cZ); continue }
  $chunkData = New-Object byte[] $oct6Dlen
  [Array]::Copy($oct6, $oct6Pos + 16, $chunkData, 0, $oct6Dlen)

  $bytes = [System.IO.File]::ReadAllBytes($regionFile)
  $tableOff = Get-TableOffset $cX $cZ
  $sectorOffset = [BitConverter]::ToInt16($bytes, 4096 + $tableOff)
  if ($sectorOffset -le 0) {
    # 分配新扇区（追加到文件末尾）
    $sectorOffset = [Math]::Ceiling($bytes.Length / 4096.0)
    $sectorBytes = [int]([Math]::Ceiling(($oct6Dlen + 16) / 4096.0)) * 4096
    $newLen = $sectorOffset * 4096 + $sectorBytes
    if ($newLen -gt $bytes.Length) {
      $newBytes = New-Object byte[] $newLen
      [Array]::Copy($bytes, $newBytes, $bytes.Length)
      $bytes = $newBytes
    }
    # 更新位置表
    $sectorOffsetShort = [BitConverter]::GetBytes([int16]$sectorOffset)
    $bytes[4096 + $tableOff] = $sectorOffsetShort[0]
    $bytes[4096 + $tableOff + 1] = $sectorOffsetShort[1]
    $bytes[4096 + $tableOff + 3] = [byte]([Math]::Ceiling(($oct6Dlen + 16) / 4096.0))
  }
  $dataPos = $sectorOffset * 4096
  $dataLength = $chunkData.Length
  $dl = [BitConverter]::GetBytes([int]$dataLength)
  [Array]::Copy($dl, 0, $bytes, $dataPos, 4)
  for ($i = 0; $i -lt 12; $i++) { $bytes[$dataPos + 4 + $i] = 0 }
  [Array]::Copy($chunkData, 0, $bytes, $dataPos + 16, $dataLength)
  [System.IO.File]::WriteAllBytes($regionFile, $bytes)
  $done++
  Write-Host ("OLD chunk({0,4},{1,2}) region({2},{3}) sector={4} dlen={5} (Oct6) OK" -f $cX,$cZ,$rX,$rZ,$sectorOffset,$dataLength)
}

Write-Host ("RESTORE V2 DONE, total = " + $done)