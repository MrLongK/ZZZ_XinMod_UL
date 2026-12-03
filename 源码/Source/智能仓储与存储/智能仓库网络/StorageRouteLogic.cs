using System;
using System.Collections.Generic;

namespace XinStorageNet
{
    /// <summary>不依赖游戏类型的路由与提示决策；游戏对象适配留在 DumpService。</summary>
    internal enum StorageRouteKind
    {
        NoTarget,
        Tagged,
        Misc
    }

    internal struct StorageRouteChest
    {
        internal string TagId;
        internal bool Accessible;
        internal bool HasSpace;
    }

    internal struct StorageRouteResult
    {
        internal int Index;
        internal StorageRouteKind Kind;
        internal bool NeedsMiscPass;
    }

    /// <summary>路由不替物品猜分类；分类裁决统一在 TagCatalog。</summary>
    internal static class StorageRouteLogic
    {
        internal static StorageRouteResult Find(IList<StorageRouteChest> chests, string onlyTag,
            Func<string, bool> accepts, bool miscPass)
        {
            var result = new StorageRouteResult { Index = -1, Kind = StorageRouteKind.NoTarget };
            if (chests == null || accepts == null) return result;
            for (int i = 0; i < chests.Count; i++)
            {
                StorageRouteChest chest = chests[i];
                bool isMisc = IsMisc(chest.TagId);
                if (isMisc != miscPass || !MatchesOnly(chest.TagId, onlyTag)) continue;
                if (!accepts(chest.TagId)) continue;
                if (!chest.Accessible || !chest.HasSpace) continue;
                result.Index = i;
                result.Kind = isMisc ? StorageRouteKind.Misc : StorageRouteKind.Tagged;
                result.NeedsMiscPass = !isMisc && onlyTag == null;
                return result;
            }
            result.NeedsMiscPass = !miscPass && onlyTag == null;
            return result;
        }

        /// <summary>杂项是纯物品资格，与当前领地有没有某种箱子无关。</summary>
        internal static bool EligibleForMisc(bool participatesInCrafting, bool acceptedByPrecedingCategory)
        {
            return !participatesInCrafting && !acceptedByPrecedingCategory;
        }

        internal static bool MatchesOnly(string tagId, string onlyTag)
        {
            return onlyTag == null || string.Equals(tagId, onlyTag, StringComparison.OrdinalIgnoreCase);
        }

        internal static bool IsMisc(string tagId)
        {
            return string.Equals(tagId, "misc", StringComparison.OrdinalIgnoreCase);
        }

        internal static string AutomaticPurpose(string id)
        {
            id = id.ToLowerInvariant();
            if (id == "smallengine" || id == "carbattery" || id == "ulmcarbattery") return "vehicles";
            if (id.StartsWith("ulm", StringComparison.Ordinal) && id.Contains("engine")) return "vehicles";
            if (id == "ulmelectricmotor" || id == "ulmresourceelectricmotor") return "vehicles";
            if (id.Contains("chassis") || id.Contains("handlebars") || id.Contains("wheel")
                || id.Contains("supercharger") || id.Contains("minibikeaccessories")
                || id.Contains("motorcycleaccessories") || id.Contains("truckaccessories")
                || id.Contains("gyrocopteraccessories")) return "vehicles";
            // 不能只凭词缀令牌的名字绕过杂项的配方与前置类别门禁。
            if (id.StartsWith("drug", StringComparison.Ordinal)) return "medical";
            if (id.StartsWith("drink", StringComparison.Ordinal) || id.StartsWith("ulmdrink", StringComparison.Ordinal)) return "drinks";
            if (id.StartsWith("food", StringComparison.Ordinal)) return "food";
            if (id.StartsWith("ammo", StringComparison.Ordinal) || id.StartsWith("ulmammo", StringComparison.Ordinal)) return "ammo";
            if (id.StartsWith("mod", StringComparison.Ordinal) || id.StartsWith("ulmmod", StringComparison.Ordinal)) return "mods";
            if (id.StartsWith("book", StringComparison.Ordinal) || id.StartsWith("ulmbook", StringComparison.Ordinal)) return "books";
            if (id.StartsWith("quest", StringComparison.Ordinal) || id.Contains("bundle")) return "quests";
            return null;
        }

        internal static string LeftReason(IList<StorageRouteChest> chests, string onlyTag,
            string predictedTag, bool itemInfoAvailable, Func<string, bool> accepts, out string leftTag)
        {
            leftTag = onlyTag ?? predictedTag;
            bool hasChest = false, hasMisc = false, hasNormal = false;
            bool accepted = false, acceptedFull = false, acceptedLocked = false;
            if (chests != null)
            {
                for (int i = 0; i < chests.Count; i++)
                {
                    StorageRouteChest chest = chests[i];
                    if (string.IsNullOrEmpty(chest.TagId) || !MatchesOnly(chest.TagId, onlyTag)) continue;
                    hasChest = true;
                    bool misc = IsMisc(chest.TagId);
                    if (misc) hasMisc = true; else hasNormal = true;
                    if (!chest.Accessible)
                    {
                        if (Accepts(accepts, chest.TagId)) acceptedLocked = true;
                        continue;
                    }
                    if (!Accepts(accepts, chest.TagId)) continue;
                    accepted = true;
                    leftTag = chest.TagId;
                    if (!chest.HasSpace) acceptedFull = true;
                }
            }
            if (acceptedFull) return "folder_full";
            if (acceptedLocked) return "no_access";
            if (!hasChest) return "no_tagged_chest";
            if (!itemInfoAvailable) return "unclassified";
            // 只有未匹配、准备走杂项兜底的物品才缺 misc；明确分类缺箱仍报它自己的类别。
            if (onlyTag == null && hasNormal && !hasMisc && IsMisc(predictedTag)) leftTag = "misc";
            if (accepted) return "folder_full";
            return "no_chest";
        }

        internal static string LeftMessage(string reason, string category)
        {
            switch (reason)
            {
                case "strict_misc_ineligible": return "物品参与合成或可归入前置分类，不符合杂项条件";
                case "folder_full": return category != null ? category + "箱已满" : "箱子都满了";
                case "no_chest":
                    return category == "杂项" ? "没有杂项箱，符合条件的物品已保留在背包"
                        : category != null ? "没有可接收的「" + category + "」箱"
                        : "物品参与合成或不符合杂项条件，已保留在背包";
                case "no_access": return category != null ? "「" + category + "」箱已锁定或没有权限" : "匹配箱已锁定或没有权限";
                case "unclassified": return "物品信息读取失败，物品已保留在背包";
                case "excluded": return "该物品按安全规则保留在背包";
                case "no_tagged_chest": return "领地里没有贴标签的箱子";
                default: return "没有可用的箱子";
            }
        }

        private static bool Accepts(Func<string, bool> accepts, string tagId)
        {
            return accepts != null && accepts(tagId);
        }
    }
}
