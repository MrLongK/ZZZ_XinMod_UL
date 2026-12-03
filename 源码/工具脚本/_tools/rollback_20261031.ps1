# 工作区重组回滚脚本（2026-10-31 自动生成，来源 MANIFEST_20261031.txt）

# 用法: powershell -NoProfile -ExecutionPolicy Bypass -File _tools/rollback_20261031.ps1

# 作用: 把本次移动全部还原到原位置（逆序）

$ErrorActionPreference = 'Stop'

$root = 'C:\Users\Administrator\Documents\deepseek-harness\七日杀MOD处理工作区'

$n = 0

if (Test-Path (Join-Path $root 'docs/Hub显示性能问题_整合报告_20261031.md')) { Move-Item -LiteralPath (Join-Path $root 'docs/Hub显示性能问题_整合报告_20261031.md') -Destination (Join-Path $root 'Hub显示性能问题_整合报告_20261031.md') -Force; $n++ }

if (Test-Path (Join-Path $root 'deliverables/源码对照包_智能存取_20261029')) { Move-Item -LiteralPath (Join-Path $root 'deliverables/源码对照包_智能存取_20261029') -Destination (Join-Path $root '源码对照包_智能存取_20261029') -Force; $n++ }

if (Test-Path (Join-Path $root 'deliverables/源码对照包_Hub显示_20261031')) { Move-Item -LiteralPath (Join-Path $root 'deliverables/源码对照包_Hub显示_20261031') -Destination (Join-Path $root '源码对照包_Hub显示_20261031') -Force; $n++ }

if (Test-Path (Join-Path $root 'projects/AutoFuel.csproj')) { Move-Item -LiteralPath (Join-Path $root 'projects/AutoFuel.csproj') -Destination (Join-Path $root 'AutoFuel.csproj') -Force; $n++ }

if (Test-Path (Join-Path $root 'projects/AutoFuel')) { Move-Item -LiteralPath (Join-Path $root 'projects/AutoFuel') -Destination (Join-Path $root 'AutoFuel') -Force; $n++ }

if (Test-Path (Join-Path $root 'archive/1')) { Move-Item -LiteralPath (Join-Path $root 'archive/1') -Destination (Join-Path $root '1') -Force; $n++ }

if (Test-Path (Join-Path $root 'projects/Properties')) { Move-Item -LiteralPath (Join-Path $root 'projects/Properties') -Destination (Join-Path $root 'Properties') -Force; $n++ }

if (Test-Path (Join-Path $root 'archive/src_rebuild')) { Move-Item -LiteralPath (Join-Path $root 'archive/src_rebuild') -Destination (Join-Path $root 'src_rebuild') -Force; $n++ }

if (Test-Path (Join-Path $root 'archive/_tmp_readme')) { Move-Item -LiteralPath (Join-Path $root 'archive/_tmp_readme') -Destination (Join-Path $root '_tmp_readme') -Force; $n++ }

if (Test-Path (Join-Path $root 'archive/_tmp')) { Move-Item -LiteralPath (Join-Path $root 'archive/_tmp') -Destination (Join-Path $root '_tmp') -Force; $n++ }

if (Test-Path (Join-Path $root 'archive/_poi_work')) { Move-Item -LiteralPath (Join-Path $root 'archive/_poi_work') -Destination (Join-Path $root '_poi_work') -Force; $n++ }

if (Test-Path (Join-Path $root 'archive/shots')) { Move-Item -LiteralPath (Join-Path $root 'archive/shots') -Destination (Join-Path $root 'shots') -Force; $n++ }

if (Test-Path (Join-Path $root 'archive/_backup')) { Move-Item -LiteralPath (Join-Path $root 'archive/_backup') -Destination (Join-Path $root '_backup') -Force; $n++ }

if (Test-Path (Join-Path $root 'archive/旧mod归档_20261024')) { Move-Item -LiteralPath (Join-Path $root 'archive/旧mod归档_20261024') -Destination (Join-Path $root '旧mod归档_20261024') -Force; $n++ }

if (Test-Path (Join-Path $root 'archive/存档备份_20261024_损坏修复前')) { Move-Item -LiteralPath (Join-Path $root 'archive/存档备份_20261024_损坏修复前') -Destination (Join-Path $root '存档备份_20261024_损坏修复前') -Force; $n++ }

if (Test-Path (Join-Path $root 'scripts/_poi_ui.cs')) { Move-Item -LiteralPath (Join-Path $root 'scripts/_poi_ui.cs') -Destination (Join-Path $root '_poi_ui.cs') -Force; $n++ }

if (Test-Path (Join-Path $root 'scripts/min_event_action_explode.cs')) { Move-Item -LiteralPath (Join-Path $root 'scripts/min_event_action_explode.cs') -Destination (Join-Path $root 'min_event_action_explode.cs') -Force; $n++ }

if (Test-Path (Join-Path $root 'scripts/_tmp_dot4.py')) { Move-Item -LiteralPath (Join-Path $root 'scripts/_tmp_dot4.py') -Destination (Join-Path $root '_tmp_dot4.py') -Force; $n++ }

if (Test-Path (Join-Path $root 'scripts/_tmp_dot3.py')) { Move-Item -LiteralPath (Join-Path $root 'scripts/_tmp_dot3.py') -Destination (Join-Path $root '_tmp_dot3.py') -Force; $n++ }

if (Test-Path (Join-Path $root 'scripts/_tmp_dot2.py')) { Move-Item -LiteralPath (Join-Path $root 'scripts/_tmp_dot2.py') -Destination (Join-Path $root '_tmp_dot2.py') -Force; $n++ }

if (Test-Path (Join-Path $root 'scripts/_tmp_dot.py')) { Move-Item -LiteralPath (Join-Path $root 'scripts/_tmp_dot.py') -Destination (Join-Path $root '_tmp_dot.py') -Force; $n++ }

if (Test-Path (Join-Path $root 'scripts/_tmp_verify.ps1')) { Move-Item -LiteralPath (Join-Path $root 'scripts/_tmp_verify.ps1') -Destination (Join-Path $root '_tmp_verify.ps1') -Force; $n++ }

if (Test-Path (Join-Path $root 'scripts/_tmp_scan_ul_vehicle.ps1')) { Move-Item -LiteralPath (Join-Path $root 'scripts/_tmp_scan_ul_vehicle.ps1') -Destination (Join-Path $root '_tmp_scan_ul_vehicle.ps1') -Force; $n++ }

if (Test-Path (Join-Path $root 'scripts/_tmp_check_props2.ps1')) { Move-Item -LiteralPath (Join-Path $root 'scripts/_tmp_check_props2.ps1') -Destination (Join-Path $root '_tmp_check_props2.ps1') -Force; $n++ }

if (Test-Path (Join-Path $root 'scripts/_tmp_check_props.ps1')) { Move-Item -LiteralPath (Join-Path $root 'scripts/_tmp_check_props.ps1') -Destination (Join-Path $root '_tmp_check_props.ps1') -Force; $n++ }

if (Test-Path (Join-Path $root 'scripts/_deploy_territory_watchdog.ps1')) { Move-Item -LiteralPath (Join-Path $root 'scripts/_deploy_territory_watchdog.ps1') -Destination (Join-Path $root '_deploy_territory_watchdog.ps1') -Force; $n++ }

if (Test-Path (Join-Path $root 'scripts/recompile_4plugins.ps1')) { Move-Item -LiteralPath (Join-Path $root 'scripts/recompile_4plugins.ps1') -Destination (Join-Path $root 'recompile_4plugins.ps1') -Force; $n++ }

if (Test-Path (Join-Path $root 'scripts/restore_chunks_v2.ps1')) { Move-Item -LiteralPath (Join-Path $root 'scripts/restore_chunks_v2.ps1') -Destination (Join-Path $root 'restore_chunks_v2.ps1') -Force; $n++ }

if (Test-Path (Join-Path $root 'scripts/restore_chunks.ps1')) { Move-Item -LiteralPath (Join-Path $root 'scripts/restore_chunks.ps1') -Destination (Join-Path $root 'restore_chunks.ps1') -Force; $n++ }

if (Test-Path (Join-Path $root 'scripts/rewrite_desc_123.ps1')) { Move-Item -LiteralPath (Join-Path $root 'scripts/rewrite_desc_123.ps1') -Destination (Join-Path $root 'rewrite_desc_123.ps1') -Force; $n++ }

if (Test-Path (Join-Path $root 'scripts/fix_localization.ps1')) { Move-Item -LiteralPath (Join-Path $root 'scripts/fix_localization.ps1') -Destination (Join-Path $root 'fix_localization.ps1') -Force; $n++ }

if (Test-Path (Join-Path $root 'scripts/merge_configs.ps1')) { Move-Item -LiteralPath (Join-Path $root 'scripts/merge_configs.ps1') -Destination (Join-Path $root 'merge_configs.ps1') -Force; $n++ }

if (Test-Path (Join-Path $root 'scripts/add_20_ammo_recipes_trader.ps1')) { Move-Item -LiteralPath (Join-Path $root 'scripts/add_20_ammo_recipes_trader.ps1') -Destination (Join-Path $root 'add_20_ammo_recipes_trader.ps1') -Force; $n++ }

if (Test-Path (Join-Path $root 'scripts/add_20_ammo_loc.ps1')) { Move-Item -LiteralPath (Join-Path $root 'scripts/add_20_ammo_loc.ps1') -Destination (Join-Path $root 'add_20_ammo_loc.ps1') -Force; $n++ }

if (Test-Path (Join-Path $root 'scripts/add_20_ammo.ps1')) { Move-Item -LiteralPath (Join-Path $root 'scripts/add_20_ammo.ps1') -Destination (Join-Path $root 'add_20_ammo.ps1') -Force; $n++ }

if (Test-Path (Join-Path $root 'artifacts/_tpl_patch.txt')) { Move-Item -LiteralPath (Join-Path $root 'artifacts/_tpl_patch.txt') -Destination (Join-Path $root '_tpl_patch.txt') -Force; $n++ }

if (Test-Path (Join-Path $root 'artifacts/_tpl_orig.txt')) { Move-Item -LiteralPath (Join-Path $root 'artifacts/_tpl_orig.txt') -Destination (Join-Path $root '_tpl_orig.txt') -Force; $n++ }

if (Test-Path (Join-Path $root 'artifacts/Mod_class_decomp.txt')) { Move-Item -LiteralPath (Join-Path $root 'artifacts/Mod_class_decomp.txt') -Destination (Join-Path $root 'Mod_class_decomp.txt') -Force; $n++ }

if (Test-Path (Join-Path $root 'artifacts/_nav_cls.txt')) { Move-Item -LiteralPath (Join-Path $root 'artifacts/_nav_cls.txt') -Destination (Join-Path $root '_nav_cls.txt') -Force; $n++ }

if (Test-Path (Join-Path $root 'artifacts/_decomp')) { Move-Item -LiteralPath (Join-Path $root 'artifacts/_decomp') -Destination (Join-Path $root '_decomp') -Force; $n++ }

if (Test-Path (Join-Path $root 'artifacts/ul_decomp.txt')) { Move-Item -LiteralPath (Join-Path $root 'artifacts/ul_decomp.txt') -Destination (Join-Path $root 'ul_decomp.txt') -Force; $n++ }

if (Test-Path (Join-Path $root 'artifacts/assembly_csharp_full.txt')) { Move-Item -LiteralPath (Join-Path $root 'artifacts/assembly_csharp_full.txt') -Destination (Join-Path $root 'assembly_csharp_full.txt') -Force; $n++ }

if ($n -eq 0) { Write-Host '没有需要回滚的项' } else { Write-Host ('已回滚 ' + $n + ' 项') }

