# Restore 16 corrupted chunks from error_backup files
$saveDir = "C:\Users\Administrator\AppData\Roaming\7DaysToDie\UndeadLegacy\Saves\Mahude Valley\My Game\Region"
$archive = "C:\Users\Administrator\Documents\deepseek-harness\七日杀MOD处理工作区\存档备份_20261024_损坏修复前\Region残留文件"
$backupDir = "C:\Users\Administrator\Documents\deepseek-harness\七日杀MOD处理工作区\存档备份_20261024_损坏修复前\Region修复前备份"

New-Item -ItemType Directory -Force -Path $backupDir | Out-Null
Copy-Item (Join-Path $saveDir "r.-4.2.7rg") $backupDir -Force
Copy-Item (Join-Path $saveDir "r.-4.4.7rg") $backupDir -Force
Copy-Item (Join-Path $saveDir "r.-5.2.7rg") $backupDir -Force
Write-Host "Backup done -> $backupDir"

function Get-TableOffset([int]$cX, [int]$cZ) {
  $num = $cX % 32
  $num2 = $cZ % 32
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

$chunks = @(
  @(-106,69,'comp'),@(-112,64,'comp'),@(-113,72,'comp'),@(-119,128,'comp'),
  @(-121,71,'comp'),@(-123,73,'comp'),@(-123,81,'comp'),@(-124,66,'comp'),@(-127,92,'comp'),
  @(-114,76,'uncomp'),@(-114,77,'uncomp'),@(-115,77,'uncomp'),
  @(-129,71,'uncomp'),@(-129,76,'uncomp'),@(-130,69,'uncomp'),@(-130,70,'uncomp')
)

foreach ($c in $chunks) {
  $cX = $c[0]; $cZ = $c[1]; $type = $c[2]
  $rX = [Math]::Floor($cX / 32.0)
  $rZ = [Math]::Floor($cZ / 32.0)
  $regionFile = Join-Path $saveDir ("r.{0}.{1}.7rg" -f $rX, $rZ)

  $bytes = [System.IO.File]::ReadAllBytes($regionFile)
  $tableOff = Get-TableOffset $cX $cZ
  $sectorOffset = [BitConverter]::ToInt16($bytes, 4096 + $tableOff)
  $sectorLength = $bytes[4096 + $tableOff + 3]

  if ($sectorOffset -le 0) { Write-Host "chunk $cX,$cZ sectorOffset<=0 SKIP"; continue }
  if ($sectorLength -le 0) { Write-Host "chunk $cX,$cZ sectorLength<=0 SKIP"; continue }

  if ($type -eq 'comp') {
    $compFile = Join-Path $archive ("error_backup_{0}_{1}.comp.bak" -f $cX, $cZ)
    if (-not (Test-Path $compFile)) { Write-Host "chunk $cX,$cZ comp.bak missing SKIP"; continue }
    $chunkData = [System.IO.File]::ReadAllBytes($compFile)
  } else {
    $uncompFile = Join-Path $archive ("error_backup_{0}_{1}.uncomp.bak" -f $cX, $cZ)
    if (-not (Test-Path $uncompFile)) { Write-Host "chunk $cX,$cZ uncomp.bak missing SKIP"; continue }
    $uncomp = [System.IO.File]::ReadAllBytes($uncompFile)
    $deflate = Compress-Deflate $uncomp
    $chunkData = New-Object byte[] (8 + $deflate.Length)
    $chunkData[0] = 0x74; $chunkData[1] = 0x74; $chunkData[2] = 0x63; $chunkData[3] = 0x00
    $chunkData[4] = 0x2F; $chunkData[5] = 0x00; $chunkData[6] = 0x00; $chunkData[7] = 0x00
    [Array]::Copy($deflate, 0, $chunkData, 8, $deflate.Length)
  }

  $dataLength = $chunkData.Length
  $dataPos = $sectorOffset * 4096
  $sectorBytes = [int]$sectorLength * 4096

  if ($dataPos + $sectorBytes -gt $bytes.Length) {
    $newBytes = New-Object byte[] ($dataPos + $sectorBytes)
    [Array]::Copy($bytes, $newBytes, $bytes.Length)
    $bytes = $newBytes
  }

  for ($i = 0; $i -lt $sectorBytes; $i++) { $bytes[$dataPos + $i] = 0 }

  $header12 = New-Object byte[] 12
  # header12 stays zero (game does not read these 12 bytes)

  $dl = [BitConverter]::GetBytes([int]$dataLength)
  [Array]::Copy($dl, 0, $bytes, $dataPos, 4)
  [Array]::Copy($header12, 0, $bytes, $dataPos + 4, 12)
  [Array]::Copy($chunkData, 0, $bytes, $dataPos + 16, $dataLength)

  [System.IO.File]::WriteAllBytes($regionFile, $bytes)

  Write-Host ("chunk {0,4},{1,3} region({2},{3}) sector={4} len={5} dataLength={6} [{7}] OK" -f $cX,$cZ,$rX,$rZ,$sectorOffset,$sectorLength,$dataLength,$type)
}
Write-Host "RESTORE DONE"