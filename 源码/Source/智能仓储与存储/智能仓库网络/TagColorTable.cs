using UnityEngine;

namespace XinStorageNet
{
    /// <summary>
    /// 标签 → 颜色 的唯一映射表（任务书要求「统一放一个静态表，不散落代码」）。
    ///
    /// 配色依据：
    ///   · 用户 2026-10-28 提供的参考截图（俄语「Категории сети」标签列表）——护甲蓝 / 弹药黄 /
    ///     食物绿 / 饮料青 / 资源米白 / 医疗品红；
    ///   · 与任务书举例重叠的项以任务书为准（武器紫、医疗红）；
    ///   · 我们的标签清单是 items.xml 实证的 13 个，参考图里那套模组/知识/建筑/套装不在其中，
    ///     所以只借「颜色风格」，不照搬它的标签集合。
    ///
    /// 颜色取值刻意都拉高了亮度（普遍 ≥180），因为准星提示叠在游戏画面上，
    /// 深色在暗背景会糊成一片；浅色配合 outline 描边在亮/暗墙面都能读。
    /// </summary>
    internal static class TagColorTable
    {
        /// <summary>未挂签：中性灰（与已挂签的彩色形成明确对比）。</summary>
        internal static readonly Color32 NoTag = new Color32(165, 165, 170, 255);

        /// <summary>按标签 id 取色；未知/空 id 一律回落未挂签灰。</summary>
        internal static Color32 Of(string tagId)
        {
            if (string.IsNullOrEmpty(tagId)) return NoTag;
            switch (tagId)
            {
                case "armor":    return new Color32( 96, 165, 250, 255); // 护甲   蓝
                case "weapon":   return new Color32(198, 140, 255, 255); // 武器   紫
                case "weapons":  return new Color32(198, 140, 255, 255); // 武器（参考模组 id，复数）
                case "resources":return new Color32(226, 214, 178, 255); // 资源（参考模组 id，复数）
                case "tools":    return new Color32(255, 159,  67, 255); // 工具（参考模组 id，复数）
                case "ammo":     return new Color32(255, 214,  84, 255); // 弹药   黄
                case "tool":     return new Color32(255, 159,  67, 255); // 工具   橙
                case "food":     return new Color32(126, 217, 116, 255); // 食物   绿
                case "drink":    return new Color32( 97, 218, 214, 255); // 饮料   青
                case "medical":  return new Color32(255, 108, 108, 255); // 医疗   红
                case "resource": return new Color32(226, 214, 178, 255); // 资源   米白
                case "vehicle":  return new Color32(148, 196, 208, 255); // 载具   钢蓝
                case "junk":     return new Color32(186, 176, 156, 255); // 杂物   灰褐
                case "mods":     return new Color32(110, 231, 183, 255); // 改装件 薄荷
                case "books":    return new Color32(196, 152, 255, 255); // 书籍   浅紫
                case "building": return new Color32(214, 158,  96, 255); // 建筑   土黄
                case "drinks":   return new Color32( 97, 218, 214, 255); // 饮料   青
                case "quests":   return new Color32(255, 200, 120, 255); // 任务   琥珀
                case "vehicles": return new Color32(148, 196, 208, 255); // 载具   钢蓝
                case "traps":    return new Color32(210, 140, 100, 255); // 陷阱   铁锈
                case "electrical":return new Color32(255, 235, 120, 255); // 电气   电黄
                case "kits":     return new Color32(180, 220, 160, 255); // 套件   草绿
                case "misc":     return new Color32(186, 176, 156, 255); // 杂项   灰褐
                case "melee":    return new Color32(255, 138,  96, 255); // 近战   橙红
                case "ranged":   return new Color32(124, 186, 243, 255); // 远程   浅蓝
                case "gun":      return new Color32(232, 122, 186, 255); // 枪械   紫红
                default:         return NoTag;
            }
        }

        /// <summary>
        /// XUi 的 color 属性写法是 "R,G,B"（不带 alpha），这里统一转换，
        /// 避免每个调用点各写一份 string.Format。
        /// </summary>
        internal static string OfXui(string tagId)
        {
            Color32 c = Of(tagId);
            return c.r + "," + c.g + "," + c.b;
        }
    }
}
