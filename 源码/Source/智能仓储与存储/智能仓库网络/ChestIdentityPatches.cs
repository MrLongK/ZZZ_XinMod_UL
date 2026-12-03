using System;
using System.Reflection;
using HarmonyLib;

namespace XinStorageNet
{
    // Bug 9: only real player placement gets a new generation. Chunk.AddTileEntity is
    // deliberately not patched: it also runs for loading and prefab instantiation.
    //
    // 拆除时的标签清理【不】走 Harmony 补丁：
    // 本游戏构建里 Harmony 无法编译 Chunk.RemoveTileEntity / TileEntity.OnRemove 的补丁
    // （日志实测均为 "IL Compile Error (unknown location)"，属 Harmony 对该方法体的已知限制，
    // 与签名无关——换目标、改精确参数表都救不回）。挂上必然 3/4 失败、污染「加载不完整」。
    // 拆除后的旧标签清理已由 ChestTagRegistry.GetFor 的世代比较 + ChestIndex 的惰性扫描覆盖
    // （17 项结构 + 4 项注册表隔离断言已验证），所以此处只装 3 个放置入口即可，不引入必然失败项。
    internal static class ChestIdentityPatches
    {
        internal static int Install(Harmony harmony, out int failed)
        {
            int installed = 0;
            failed = 0;
            if (TryPatch(harmony, FindPlace(typeof(BlockLoot)), "BlockLoot.PlaceBlock",
                AfterPlaceHandler(), true)) installed++; else failed++;
            if (TryPatch(harmony, FindPlace(typeof(BlockSecureLoot)), "BlockSecureLoot.PlaceBlock",
                AfterPlaceHandler(), true)) installed++; else failed++;
            if (TryPatch(harmony, FindPlace(typeof(BlockSecureLootSigned)), "BlockSecureLootSigned.PlaceBlock",
                AfterPlaceHandler(), true)) installed++; else failed++;

            SnLog.Info("箱体身份入口安装结果：成功 " + installed + "/3，失败 " + failed
                + "（放置×3，各入口独立；拆除清理改由按世代惰性扫描处理，规避本构建 Harmony 对移除方法的 IL 编译失败）。");
            return installed;
        }

        private static MethodInfo FindPlace(Type blockType)
        {
            MethodInfo[] candidates = blockType.GetMethods(BindingFlags.Public | BindingFlags.NonPublic
                | BindingFlags.Instance | BindingFlags.Static | BindingFlags.DeclaredOnly);
            for (int i = 0; i < candidates.Length; i++)
            {
                if (candidates[i].Name != "PlaceBlock") continue;
                ParameterInfo[] p = candidates[i].GetParameters();
                if (p.Length == 3 && p[0].ParameterType == typeof(WorldBase)
                    && p[1].ParameterType == typeof(BlockPlacement.Result)
                    && p[2].ParameterType == typeof(EntityAlive)) return candidates[i];
            }
            return null;
        }

        private static HarmonyMethod AfterPlaceHandler()
        {
            // 精确参数表，避免 Harmony 在多个同名重载里选错。
            return new HarmonyMethod(typeof(ChestIdentityPatches), "AfterPlace",
                new Type[] { typeof(WorldBase), typeof(BlockPlacement.Result), typeof(EntityAlive) });
        }

        private static bool TryPatch(Harmony harmony, MethodInfo method, string name, HarmonyMethod patch, bool postfix)
        {
            try
            {
                if (method == null) throw new MissingMethodException(name);
                if (postfix) harmony.Patch(method, postfix: patch);
                else harmony.Patch(method, prefix: patch);
                return true;
            }
            catch (Exception e)
            {
                SnLog.Err("身份入口挂载失败：" + name + "：" + e.Message);
                return false;
            }
        }

        private static void AfterPlace(WorldBase _world, BlockPlacement.Result _result, EntityAlive _ea)
        {
            try
            {
                if (_world == null || _ea == null || _ea.entityType != EntityType.Player) return;
                TileEntityLootContainer loot = _world.GetTileEntity(_result.clrIdx, _result.blockPos) as TileEntityLootContainer;
                if (loot == null || !loot.bPlayerStorage || loot.entityId != -1) return;
                // 引擎只设置 bPlayerStorage，未写 bPlayerPlaced；此处补齐真实放置来源。
                // 不在 Chunk.AddTileEntity 上做，避免 POI/读档容器被误标为玩家放置。
                TileEntitySecureLootContainer secure = loot as TileEntitySecureLootContainer;
                if (secure != null) secure.bPlayerPlaced = true;
                ChestTagRegistry.OnPlaced(loot, _result.blockPos);
            }
            catch (Exception e)
            {
                SnLog.Err("放置身份登记失败（不影响方块放置）：" + e.Message);
            }
        }
    }
}
