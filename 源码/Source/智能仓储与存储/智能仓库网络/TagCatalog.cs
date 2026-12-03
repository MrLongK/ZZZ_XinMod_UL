using System;
using System.Collections.Generic;

namespace XinStorageNet
{
    internal sealed class SnTagDef
    {
        internal readonly string Id;
        internal readonly string LocKey;
        internal readonly string Fallback;

        internal SnTagDef(string id, string fallback)
        {
            Id = id;
            LocKey = "storagenet_tag_" + id;
            Fallback = fallback;
        }

        internal string Display
        {
            get
            {
                string s = null;
                try { s = Localization.Get(LocKey); } catch { s = null; }
                return string.IsNullOrEmpty(s) || s == LocKey ? Fallback : s;
            }
        }
    }

    /// <summary>
    /// 分类清单与**倾倒判定** —— 2026-10-29 第五版：改用参考模组的判定机制。
    ///
    /// 核心差别（这是玩家要求改的那一点）：
    ///   旧：物品先被判成**唯一一个**分类，再找挂了这个分类的箱子 → 判错就没救，表现成"倾倒结果不一致"。
    ///   新：照 SmartNetwork 的 `IsItemAllowed(stack, 箱子的分类)` —— **逐箱问「这件物品能不能进你」**。
    ///       一件物品可以同时被多个分类接受，从近到远遇到第一个还装得下的箱子就进。
    ///       所以只要有一只分类合理的箱子在路上，它就能落对地方，不会因为"判成 A"而错过 B 箱。
    ///
    /// 分类清单仍是参考模组的 17 项表（禁用 + 16 类）。
    /// 「套件」是装备套件功能的目标箱，不参与自动判定；「杂项」仅在无配方参与且前置分类都不收时才认。
    /// </summary>
    internal static class TagCatalog
    {
        internal static readonly SnTagDef[] All =
        {
            new SnTagDef("armor",      "护甲"),
            new SnTagDef("medical",    "医疗"),
            new SnTagDef("food",       "食物"),
            new SnTagDef("drinks",     "饮料"),
            new SnTagDef("ammo",       "弹药"),
            new SnTagDef("weapons",    "武器"),
            new SnTagDef("tools",      "工具"),
            new SnTagDef("resources",  "资源"),
            new SnTagDef("mods",       "配件"),
            new SnTagDef("books",      "书籍"),
            new SnTagDef("quests",     "任务"),
            new SnTagDef("vehicles",   "载具"),
            new SnTagDef("traps",      "陷阱"),
            new SnTagDef("electrical", "电气"),
            new SnTagDef("kits",       "套件"),
            new SnTagDef("misc",       "杂项")
        };

        private const string DefaultGroup = "decor/miscellaneous";
        private static bool s_inited;

        // ===== v1.2.0：分类映射表（Config\1_storage_net_mapping.csv + 1_storage_net_manual.csv）=====
        // 查询顺序：手动覆盖 → 映射表 → 现有 Accepts 兜底。前两者无可靠结论时走 Accepts，
        // 且走兜底时打限流 WARN —— 兜底命中本身就是「这张表漏了这件物品」的证据，必须持续暴露。
        // 两张表都可能只有表头（数据还没产出）：0 条时整条链路退化成纯 Accepts，不抛异常、不报 ERR。
        /// <summary>该物品的分类由谁决定。</summary>
        internal const int CatFromNone = 0;
        internal const int CatFromManual = 1;
        internal const int CatFromMapping = 2;

        private static readonly Dictionary<string, string> s_manualCat =
            new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        private static readonly Dictionary<string, string> s_mappedCat =
            new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        private static readonly Dictionary<string, bool> s_fallbackWarned =
            new Dictionary<string, bool>(StringComparer.OrdinalIgnoreCase);
        private static readonly Dictionary<int, bool> s_craftingParticipation =
            new Dictionary<int, bool>();
        private static bool s_tablesLoaded;
        private static int s_fallbackTotal;

        /// <summary>映射表加载出的条数（Hub / 日志用）。</summary>
        internal static int MappingRows { get; private set; }
        internal static int ManualRows { get; private set; }

        /// <summary>兜底 WARN 的逐条上限：超过之后只计数（60 秒汇总），避免一次倾倒刷满日志。</summary>
        private const int FallbackWarnCap = 20;

        internal static void Init()
        {
            if (s_inited) return;
            s_inited = true;
            SnLog.Info("可选分类 " + All.Length + " 个：" + JoinIds());
        }

        private static string JoinIds()
        {
            var sb = new System.Text.StringBuilder();
            for (int i = 0; i < All.Length; i++)
            {
                if (i > 0) sb.Append(',');
                sb.Append(All[i].Id);
            }
            return sb.ToString();
        }

        internal static SnTagDef Find(string id)
        {
            if (string.IsNullOrEmpty(id)) return null;
            for (int i = 0; i < All.Length; i++)
                if (string.Equals(All[i].Id, id, StringComparison.OrdinalIgnoreCase)) return All[i];
            return null;
        }

        internal static int IndexOf(string tagId)
        {
            for (int i = 0; i < All.Length; i++)
                if (string.Equals(All[i].Id, tagId, StringComparison.OrdinalIgnoreCase)) return i;
            return -1;
        }

        internal static SnTagDef At(int idx)
        {
            if (idx < 0 || idx >= All.Length) return null;
            return All[idx];
        }

        internal static string Normalize(string id)
        {
            if (string.IsNullOrEmpty(id)) return null;
            string s = id.Trim().ToLowerInvariant();
            switch (s)
            {
                case "weapon": return "weapons";
                case "tool": return "tools";
                case "resource": return "resources";
                case "drink": return "drinks";
                case "vehicle": return "vehicles";
                case "junk": return "misc";
                case "building": return "resources";
            }
            return Find(s) != null ? s : null;
        }

        /// <summary>
        /// **硬排除**判定：货币与储物容器方块 —— 任何箱子都不收（含杂项箱）。
        /// 非空、非杂项人工类别可豁免；空人工分类不豁免，misc 另过严格门禁。
        ///
        /// v1.2.30 新增：倾倒路由用它把这类物品挡在标签路由**之外**。
        /// 旧口径只把 casinoCoin 跳过（BankBridge.IsCoin），其它货币（旧纸币 oldCash、
        /// ducks）会进入标签路由，被所有箱子拒绝后因为「预测分类=misc」被提示成
        /// 「没有杂项箱」—— 误导（实测：旧纸币 x10 → 没有杂项箱）。
        /// </summary>
        internal static bool IsHardExcluded(ItemClass ic)
        {
            if (ic == null) return false;
            try
            {
                Init();
                string id = ic.GetItemName();
                if (string.IsNullOrEmpty(id)) return false;
                id = id.ToLowerInvariant();
                // 只有非空、非杂项的人工类别可豁免硬排除；空分类只是未裁决，
                // 而 misc 必须经过与 Accepts 相同的配方及前置类别门禁。
                string manualCat;
                if (s_manualCat.Count > 0 && s_manualCat.TryGetValue(id, out manualCat))
                {
                    if (manualCat.Length > 0 && manualCat != "misc") return false;
                    if (manualCat == "misc" && IsStrictMisc(id, GroupsOf(ic), null, ic)) return false;
                }
                string tags = null;
                try { tags = ic.ItemTags.ToString().ToLowerInvariant(); } catch { tags = null; }
                if (IsCurrency(id, tags)) return true;
                if (IsStorageContainer(ic, id)) return true;
                return false;
            }
            catch (Exception e)
            {
                SnLog.Warn("安全排除判定异常，物品保留背包：" + e.Message);
                return true; // 证据未知时不让物品绕过货币/容器安全排除。
            }
        }

        /// <summary>
        /// 核心：这只箱子（分类 cat）收不收这件物品 —— 参考模组 `IsItemAllowed` 的等价物。
        /// 同一件物品可以被多个分类同时接受，这正是我们要的宽松度。
        /// </summary>
        internal static bool Accepts(string cat, ItemClass ic)
        {
            if (string.IsNullOrEmpty(cat) || ic == null) return false;
            Init();
            try
            {
                string id = ic.GetItemName();
                if (string.IsNullOrEmpty(id)) return false;
                id = id.ToLowerInvariant();

                // v1.2.0 修正：方块物品的分组在 Block.GroupNames（见 GroupsOf 注释），
                // 原来直接读 ic.Groups 对方块永远拿到默认值 → 方块物品一条分组判据都命不中。
                string[] g = GroupsOf(ic);
                string tags = null;
                try { tags = ic.ItemTags.ToString().ToLowerInvariant(); } catch { tags = null; }

                string c = Normalize(cat);
                if (c == null) c = cat.Trim().ToLowerInvariant();
                if (c == "kits") return false;                       // 套件箱只当目标箱，不自动收

                // 非空、非杂项人工裁决可凌驾货币/容器硬排除；但 2026-11-03 起，
                // 用户定义的 misc 不是人工永久豁免区：参与配方或有前置分类均不得入杂项。
                string manualCat;
                if (s_manualCat.Count > 0 && s_manualCat.TryGetValue(id, out manualCat))
                {
                    NoteTableHit(id, manualCat, CatFromManual);
                    // 空人工分类与空映射同样代表尚无可靠结论，继续运行时用途判定；
                    // 若最终无前置归宿，仍须通过严格杂项门禁，而不是永久禁止入箱。
                    if (manualCat.Length == 0)
                    {
                        if (IsCurrency(id, tags) || IsStorageContainer(ic, id)) return false;
                        return c == "misc" ? IsStrictMisc(id, g, tags, ic) : Predicate(c, id, g, tags, ic);
                    }
                    if (manualCat == "misc") return c == "misc" && IsStrictMisc(id, g, tags, ic);
                    return string.Equals(manualCat, c, StringComparison.Ordinal);
                }

                // 硬排除：货币与储物容器方块，任何箱子都不收（manual 未裁决时才生效）
                if (IsCurrency(id, tags)) return false;
                if (IsStorageContainer(ic, id)) return false;

                // 高置信例外优先；载具用途再覆盖生成表的 Resources 页签误判。
                // 食物/饮料等真歧义物品仍由 manual 优先裁决，不由用途规则强行覆盖。
                string curated = Override(id);
                if (curated != null) return curated == c;
                string purpose = AutomaticPurpose(id);
                if (purpose == "vehicles") return purpose == c;

                // ② 映射表。空分类只代表生成器没有可靠结论，不等于「禁止入箱」；
                // 玩家既然已经持有它，就继续走用途规则，最后由严格 misc 门禁裁决。
                string tableCat;
                int from = TableCat(id, out tableCat);
                if (from != CatFromNone && tableCat.Length > 0)
                {
                    NoteTableHit(id, tableCat, from);
                    // 表内旧 misc 或第三方新增记录也必须经过同一道严格门禁，
                    // 不能因为提前写入 misc 就跳过配方及前置类别证据。
                    if (tableCat == "misc") return c == "misc" && IsStrictMisc(id, g, tags, ic);
                    return string.Equals(tableCat, c, StringComparison.Ordinal);
                }

                // ③ 用途兜底。其它正常分类都不接收时，misc 才接收。
                if (from != CatFromNone) NoteTableHit(id, "", from);
                NoteFallback(id, c);
                if (c == "misc") return IsStrictMisc(id, g, tags, ic);
                return Predicate(c, id, g, tags, ic);
            }
            catch (Exception e)
            {
                SnLog.Err("分类判定异常，物品保留背包：" + e);
                return false;
            }
        }

        /// <summary>
        /// 分组数组的统一取法。
        /// v1.2.0 修正（反编译实证）：物品分组在 ItemClass.Groups，方块分组在 Block.GroupNames
        /// —— 方块物品的 ItemClass.Groups 恒为默认值，所以原代码对所有方块物品 HasGroup 永远 false。
        /// 注意 Block.GroupNames 是按 Group 文本驻留缓存共享的数组实例（Block.cs:537 / 1242），
        /// 这里只读，禁止原地改元素。
        /// </summary>
        private static string[] GroupsOf(ItemClass ic)
        {
            if (ic != null)
            {
                try
                {
                    if (ic.IsBlock())
                    {
                        Block b = ic.GetBlock();
                        if (b != null && b.GroupNames != null && b.GroupNames.Length > 0) return b.GroupNames;
                    }
                }
                catch { }
            }
            try { return ic.Groups; } catch { return null; }
        }

        /// <summary>查表：1 = 手动覆盖，2 = 映射表，0 = 未收录。空分类 = 尚无可靠结论，继续运行时判定。</summary>
        private static int TableCat(string itemLower, out string cat)
        {
            cat = null;
            if (string.IsNullOrEmpty(itemLower)) return CatFromNone;
            if (s_manualCat.Count > 0 && s_manualCat.TryGetValue(itemLower, out cat)) return CatFromManual;
            if (s_mappedCat.Count > 0 && s_mappedCat.TryGetValue(itemLower, out cat)) return CatFromMapping;
            cat = null;
            return CatFromNone;
        }

        /// <summary>第一次被表命中时打一条「已生效」日志（规范：加载日志 + 首次生效日志）。</summary>
        private static void NoteTableHit(string id, string cat, int from)
        {
            if (!SnLog.Once(from == CatFromManual ? "cat-table-first-manual" : "cat-table-first-mapping")) return;
            SnLog.Info("分类表已生效：首个命中 " + id + " → "
                + (cat.Length == 0 ? "（空 = 生成器无结论，继续用途判定）" : cat)
                + "，来源=" + (from == CatFromManual ? "manual 手动覆盖" : "mapping 映射表"));
        }

        /// <summary>
        /// 兜底命中（映射表没收录这件物品）时的限流 WARN：
        /// 每条 item 名称本会话最多 1 次 WARN，且总量不超过 FallbackWarnCap 条；
        /// 全量次数走 SnLog.Count → 每 60 秒汇总一行，持续暴露漏网规模。
        /// </summary>
        private static void NoteFallback(string id, string askedCat)
        {
            SnLog.Count("分类走 Accepts 兜底");
            s_fallbackTotal++;
            if (s_fallbackWarned.ContainsKey(id)) return;
            if (s_fallbackWarned.Count >= FallbackWarnCap)
            {
                if (s_fallbackWarned.Count == FallbackWarnCap)
                {
                    s_fallbackWarned[""] = true;
                    SnLog.Warn("映射表漏网的 item 名称已达 " + FallbackWarnCap
                        + " 个，后续只做 60 秒汇总计数（不再逐条 WARN）。累计兜底次数=" + s_fallbackTotal);
                }
                return;
            }
            s_fallbackWarned[id] = true;
            SnLog.Warn("分类走 Accepts 兜底（映射表未收录）: " + id + "，本次问的分类=" + askedCat);
        }

        /// <summary>
        /// 用户 2026-11-03 定义：杂项必须同时满足「不参与任何配方」与「前置类别都不收」。
        /// 配方产物或材料均算参与；货币/储物容器硬排除仍在调用方此前生效。
        /// 查询异常时拒绝杂项，避免在配方状态未知时误收。
        /// </summary>
        private static bool IsStrictMisc(string id, string[] g, string tags, ItemClass ic)
        {
            bool preceding = AcceptedByAny(id, g, tags, ic);
            if (preceding) return false; // 已有前置归宿时无需扫描整份配方表。
            bool crafting = ParticipatesInCrafting(ic);
            if (!StorageRouteLogic.EligibleForMisc(crafting, preceding)) return false;
            if (SnLog.Once("strict-misc-first"))
                SnLog.Info("严格杂项已生效：首个无配方参与且未匹配前置分类的物品 " + id);
            return true;
        }

        /// <summary>
        /// 使用当前实际加载的配方，而不是扫描 XML 或凭物品名猜测。
        /// GetRecipes(name) 只查产物，故另遍历 ingredients 查材料；熔炼再按原版 API 判定。
        /// </summary>
        private static bool ParticipatesInCrafting(ItemClass ic)
        {
            if (ic == null) return true;
            int type = ItemClass.GetItem(ic.GetItemName()).type;
            bool cached;
            if (s_craftingParticipation.TryGetValue(type, out cached)) return cached;
            bool result = true; // 失败安全：没有证据时不把物品送进杂项。
            bool cacheResult = false;
            try
            {
                result = false;
                List<Recipe> outputs = CraftingManager.GetRecipes(ic.GetItemName());
                if (outputs != null && outputs.Count > 0) result = true;
                if (!result)
                {
                    List<Recipe> all = CraftingManager.GetAllRecipes();
                    for (int i = 0; i < all.Count && !result; i++)
                    {
                        Recipe recipe = all[i];
                        if (recipe == null || recipe.ingredients == null) continue;
                        for (int j = 0; j < recipe.ingredients.Count; j++)
                        {
                            if (recipe.ingredients[j].itemValue.type == type) { result = true; break; }
                        }
                    }
                }
                if (!result && CraftingManager.GetScrapableRecipe(new ItemValue(type, false), 1) != null) result = true;
                cacheResult = true;
            }
            catch (Exception e)
            {
                result = true;
                SnLog.Warn("配方参与判定异常，物品本次不进入杂项（不缓存异常结果）：" + ic.GetItemName() + "；" + e.Message);
            }
            // 查询失败只约束本次判断；后续调用允许恢复，不能把暂时异常永久固化。
            // 正常配方在单机游戏加载后固定；若第三方运行时改配方，需清空缓存或重启。
            if (cacheResult) s_craftingParticipation[type] = result;
            return result;
        }

        /// <summary>除 misc / kits 外，是否有任一分类接受它（misc 的兜底判定用）。</summary>
        private static bool AcceptedByAny(string id, string[] g, string tags, ItemClass ic)
        {
            // v1.2.0 修正：原来这里把 ic 写成 null 传下去，而 IsResources 末尾有
            // if (ic != null && ic.IsBlock()) return true;  —— 传 null 让该分支失活，
            // 于是「方块物品」在直判里算 resources、走 misc 兜底时却被判成没人要而落进 misc，
            // 同一件物品两条路径结论相反。修法就是把真实 ic 透传。
            return Predicate("quests", id, g, tags, ic) || Predicate("books", id, g, tags, ic)
                || Predicate("mods", id, g, tags, ic) || Predicate("medical", id, g, tags, ic)
                || Predicate("drinks", id, g, tags, ic) || Predicate("food", id, g, tags, ic)
                || Predicate("armor", id, g, tags, ic) || Predicate("traps", id, g, tags, ic)
                || Predicate("electrical", id, g, tags, ic) || Predicate("vehicles", id, g, tags, ic)
                || Predicate("tools", id, g, tags, ic) || Predicate("ammo", id, g, tags, ic)
                || Predicate("weapons", id, g, tags, ic) || Predicate("resources", id, g, tags, ic);
        }

        private static bool Predicate(string c, string id, string[] g, string tags, ItemClass ic)
        {
            // 逐件例外表优先（参考 extension 的结论），命中就以它为准
            string ov = Override(id);
            if (ov != null) return ov == c;

            switch (c)
            {
                case "quests": return IsQuestItem(id, g);
                case "books": return IsBooks(id, g, tags);
                case "mods": return IsMods(id, g);
                case "medical": return IsMedical(id, g, tags);
                case "drinks": return IsDrinks(id, g);
                case "food": return IsFood(id, g, tags);
                case "armor": return IsArmor(id, g, tags);
                case "traps": return IsTraps(id, g);
                case "electrical": return IsElectrical(id, g);
                case "vehicles": return IsVehicles(id, g);
                case "tools": return IsTools(id, g);
                case "ammo": return IsAmmo(id, g, tags);
                case "weapons": return IsWeapons(id, g, tags);
                case "resources": return IsResources(id, g, tags, ic);
            }
            return false;
        }

        /// <summary>给界面用的"这件物品大概属于哪类"（Hub 星号标注等）。不改倾倒行为。</summary>
        internal static string TagOf(ItemClass ic)
        {
            if (ic == null) return null;
            // 必须与 Accepts 同一套优先级，避免界面写「资源」而倾倒实际进「载具」。
            string itemLower = null;
            try { itemLower = ic.GetItemName(); } catch { itemLower = null; }
            if (!string.IsNullOrEmpty(itemLower))
            {
                Init();
                itemLower = itemLower.ToLowerInvariant();
                string curated = Override(itemLower);
                if (curated != null) return curated;
                string tableCat;
                int from = TableCat(itemLower, out tableCat);
                if (from != CatFromNone && tableCat.Length > 0)
                    return tableCat == "misc" ? (Accepts("misc", ic) ? "misc" : null) : tableCat;
                // 空分类必须继续走与 Accepts 相同的用途判定，不能直接显示为无分类。
                // 只让 Accepts 实际会覆盖映射表的载具用途例外参与显示；
                // 其它用途必须在空分类时由后续 Predicate 统一判断，避免显示与路由分叉。
                string purpose = AutomaticPurpose(itemLower);
                if (purpose == "vehicles") return purpose;
            }
            for (int i = 0; i < All.Length; i++)
            {
                string c = All[i].Id;
                if (c == "kits" || c == "misc") continue;
                if (Accepts(c, ic)) return c;
            }
            if (Accepts("misc", ic)) return "misc";
            return null; // 参与配方但无法归入前置类别：不是杂项，也不冒充未分类。
        }

        /// <summary>生成表无法可靠判断的载具零件，按物品实际用途自动归入载具。</summary>
        internal static string AutomaticPurpose(string id)
        {
            // 创造菜单的 Resources/Candy 等页签只说明摆放位置，不覆盖物品实际用途。
            return StorageRouteLogic.AutomaticPurpose(id);
        }

        private static string Override(string id)
        {
            switch (id)
            {
                case "foodgrilledmeat":
                case "foodshamsandwich": return "food";
                case "foodhoney": return "drinks";
                case "drinkjarempty":
                case "ulmdrinkplasticbottleempty": return "resources";
                case "medicalbloodbag":
                case "resourcesewingkit": return "resources";
                case "bucketriverwater": return "resources";
                case "resourcecrophopsflower": return "food";
                case "meleetooltorch": return "tools";
                case "campfire":
                case "standiv": return "resources";
                case "resourcenail":
                case "nail": return "resources";
            }
            return null;
        }

        private static bool IsQuestItem(string id, string[] g)
        {
            if (id.Contains("questreward") || id.Contains("bundle") || id.Contains("supplycrate")
                || id.Contains("lootcrate") || id.Contains("challenge")) return true;
            if (id.StartsWith("quest", StringComparison.Ordinal) || id.StartsWith("q_", StringComparison.Ordinal)) return true;
            return HasGroup(g, "Quests", "QuestRewards", "Challenges", "Challenge");
        }

        private static bool IsBooks(string id, string[] g, string tags)
        {
            if (id.StartsWith("book", StringComparison.Ordinal) || id.StartsWith("ulmbook", StringComparison.Ordinal)
                || id.Contains("schematic") || id.Contains("researchdata")) return true;
            if (HasGroup(g, "Books", "Schematics", "SkillBooks", "BooksOnly")) return true;
            return HasTag(tags, "book", "schematic", "learnable", "data");
        }

        private static bool IsMods(string id, string[] g)
        {
            if (id.Contains("cookingpot") || id.Contains("grill") || id.Contains("beaker")
                || id.Contains("crucible") || id.Contains("anvil") || id.Contains("bellows")) return true;
            if (id.StartsWith("modular", StringComparison.Ordinal)) return false;
            if (id.StartsWith("mod", StringComparison.Ordinal)) return true;
            return HasGroup(g, "Mods", "Modifications", "WorkstationTools", "WeaponMods", "ArmorMods");
        }

        private static bool IsMedical(string id, string[] g, string tags)
        {
            if (id.StartsWith("medical", StringComparison.Ordinal) || id.StartsWith("drug", StringComparison.Ordinal)
                || id.StartsWith("cure", StringComparison.Ordinal)) return true;
            if (HasGroup(g, "Medical", "Drug", "TCMedical")) return true;
            return HasTag(tags, "medical");
        }

        private static bool IsDrinks(string id, string[] g)
        {
            if (id.StartsWith("drink", StringComparison.Ordinal) || id.StartsWith("ulmdrink", StringComparison.Ordinal)
                || id.StartsWith("water", StringComparison.Ordinal)) return true;
            return HasGroup(g, "Drinks", "Beverages");
        }

        private static bool IsFood(string id, string[] g, string tags)
        {
            if (HasGroup(g, "Medical", "Drug", "TCMedical", "Drinks", "Beverages")) return false;
            if (id.StartsWith("food", StringComparison.Ordinal)) return true;
            if (HasGroup(g, "Food", "Food/Cooking", "Cooking", "Candy", "CannedFood", "Meals", "Consumables")) return true;
            return HasTag(tags, "food", "consumable");
        }

        private static bool IsArmor(string id, string[] g, string tags)
        {
            if (id.StartsWith("armor", StringComparison.Ordinal) || id.StartsWith("ulmarmor", StringComparison.Ordinal)
                || id.StartsWith("clothing", StringComparison.Ordinal)
                || id.StartsWith("ulmaccessory", StringComparison.Ordinal)
                || id.StartsWith("ulmeyewear", StringComparison.Ordinal)
                || id.StartsWith("ulmfacewear", StringComparison.Ordinal)
                || id.StartsWith("ulmbackpack", StringComparison.Ordinal)) return true;
            if (HasGroup(g, "Armor", "Clothing", "LightArmor", "MediumArmor", "HeavyArmor",
                           "Facewear", "Backpacks", "Accessory")) return true;
            return HasTag(tags, "armor", "clothing");
        }

        private static bool IsTraps(string id, string[] g)
        {
            if (HasGroup(g, "Traps", "Trap", "Tools/Traps")) return true;
            if (id.Contains("spikestrap") || id.Contains("bladetrap") || id.Contains("darttrap")
                || id.Contains("electrictrap") || id.Contains("electricfence")
                || id.Contains("landmine") || id.Contains("scrapabletrap")) return true;
            return id.Contains("trap_") || id.EndsWith("trap", StringComparison.Ordinal);
        }

        private static bool IsElectrical(string id, string[] g)
        {
            if (HasGroup(g, "Electrical", "Electricity", "Power", "Electric")) return true;
            if (id.Contains("generator") || id.Contains("solarpanel") || id.Contains("solarbank")
                || id.Contains("relay") || id.Contains("pressureswitch") || id.Contains("motionsensor")
                || id.Contains("electricwire")) return true;
            return id.StartsWith("battery", StringComparison.Ordinal) || id == "burningbarrelplayer";
        }

        private static bool IsVehicles(string id, string[] g)
        {
            if (HasGroup(g, "Vehicles", "Vehicle", "Cars", "Helicopters", "VehicleParts", "VehicleMods")) return true;
            if (id.StartsWith("vehicle", StringComparison.Ordinal) || id.StartsWith("ulmvehicle", StringComparison.Ordinal)) return true;
            if (id == "smallengine" || id == "carbattery" || id == "ulmcarbattery") return true;
            if (id.StartsWith("ulm", StringComparison.Ordinal) && id.Contains("engine")) return true;
            return id.Contains("chassis") || id.Contains("handlebars") || id.Contains("wheel")
                || id.Contains("supercharger") || id.Contains("minibike") || id.Contains("motorcycle");
        }

        private static bool IsTools(string id, string[] g)
        {
            if (id.Contains("cookingpot") || id.Contains("grill") || id.Contains("beaker")
                || id.Contains("crucible") || id.Contains("anvil") || id.Contains("bellows")) return false;
            if (id.Contains("repairkit") || id.Contains("lockpick")) return true;
            if (id.StartsWith("meleetool", StringComparison.Ordinal) || id.StartsWith("ulmtool", StringComparison.Ordinal)) return true;
            return HasGroup(g, "Tools", "MiningTools", "ChoppingTools", "DiggingTools",
                           "SalvageTools", "WorkstationTools");
        }

        private static bool IsAmmo(string id, string[] g, string tags)
        {
            if (IsThrown(id)) return false;
            if (id.StartsWith("ammo", StringComparison.Ordinal) || id.StartsWith("ulmammo", StringComparison.Ordinal)) return true;
            if (id.EndsWith("arrow", StringComparison.Ordinal) || id.EndsWith("bolt", StringComparison.Ordinal)) return true;
            if (HasGroupPrefix(g, "CFAmmo") || HasGroup(g, "Ammo")) return true;
            return HasTag(tags, "ammo");
        }

        private static bool IsWeapons(string id, string[] g, string tags)
        {
            bool isTool = HasGroup(g, "Tools", "MiningTools", "ChoppingTools", "DiggingTools",
                                   "SalvageTools", "WorkstationTools");
            if (!isTool && HasGroup(g, "Weapons", "Weapons/Tools", "WeaponsAndTools", "Guns", "Ranged", "Melee",
                                    "Knives", "Swords", "Clubs", "Spears", "Batons", "Shotguns", "Pistols",
                                    "SniperRifles", "MachineGuns", "Launchers", "Blades", "Blunt")) return true;
            if (!isTool && HasTag(tags, "weapon", "ranged", "melee", "gun")) return true;
            if (id.StartsWith("meleewpn", StringComparison.Ordinal) || id.StartsWith("ulmmelee", StringComparison.Ordinal)
                || id.StartsWith("gun", StringComparison.Ordinal) || id.StartsWith("ulmgun", StringComparison.Ordinal)
                || id.StartsWith("meleehand", StringComparison.Ordinal)) return true;
            return IsThrown(id);
        }

        private static bool IsResources(string id, string[] g, string tags, ItemClass ic)
        {
            if (id.Contains("seed") || id.Contains("planted")) return false;
            if (HasGroup(g, "Books", "Schematics", "SkillBooks", "BooksOnly")) return false;
            if (HasTag(tags, "learnable", "book", "research", "schematic", "data")) return false;
            if (id.StartsWith("resource", StringComparison.Ordinal) || id.StartsWith("ulmresource", StringComparison.Ordinal)) return true;
            if (HasGroup(g, "Resources", "Chemicals", "Science", "Junk", "CFSteel", "CFTitan", "Basics")) return true;
            if (HasTag(tags, "resource")) return true;
            try { if (ic != null && ic.IsBlock()) return true; } catch { }
            return false;
        }

        private static bool IsThrown(string id)
        {
            return id.StartsWith("thrown", StringComparison.Ordinal) || id.Contains("grenade")
                || id.Contains("bomb") || id.Contains("molotov") || id.Contains("dynamite")
                || id.Contains("charge");
        }

        private static bool IsCurrency(string id, string tags)
        {
            if (id == "casinocoin" || id == "oldcash" || id == "dukes") return true;
            if (id.Contains("coin")) return true;
            if (!string.IsNullOrEmpty(tags)
                && (tags.Contains("dukes") || tags.Contains("currency") || tags.Contains("money"))) return true;
            return false;
        }

        private static bool IsStorageContainer(ItemClass ic, string id)
        {
            bool looks = id.Contains("cardboard") || id.Contains("storage")
                         || id.Contains("crate") || id.StartsWith("cnt", StringComparison.Ordinal);
            if (!looks) return false;
            try
            {
                if (!ic.IsBlock()) return false;
                var block = ic.GetBlock();
                if (block == null) return false;
                var p = block.Properties;
                if (p != null && p.Values != null)
                {
                    if (p.Values.ContainsKey("LootList") || p.Values.ContainsKey("LootContainer")) return true;
                    string grp;
                    if (p.Values.TryGetValue("Group", out grp) && !string.IsNullOrEmpty(grp)
                        && grp.IndexOf("Storage", StringComparison.OrdinalIgnoreCase) >= 0) return true;
                }
                return false;
            }
            catch { return false; }
        }

        private static bool HasGroup(string[] g, params string[] keys)
        {
            if (g == null) return false;
            for (int i = 0; i < g.Length; i++)
            {
                if (string.IsNullOrEmpty(g[i])) continue;
                string e = g[i].Trim();
                if (e.ToLowerInvariant() == DefaultGroup) continue;
                for (int k = 0; k < keys.Length; k++)
                    if (string.Equals(e, keys[k], StringComparison.OrdinalIgnoreCase)) return true;
            }
            return false;
        }

        private static bool HasGroupPrefix(string[] g, string prefix)
        {
            if (g == null) return false;
            for (int i = 0; i < g.Length; i++)
            {
                if (string.IsNullOrEmpty(g[i])) continue;
                if (g[i].Trim().StartsWith(prefix, StringComparison.OrdinalIgnoreCase)) return true;
            }
            return false;
        }

        private static bool HasTag(string tags, params string[] keys)
        {
            if (string.IsNullOrEmpty(tags)) return false;
            // 必须显式字符数组：新编译器会把 Split(char, StringSplitOptions)
            // 绑定到游戏 .NET Framework 不存在的新重载，运行时报 MissingMethodException。
            string[] arr = tags.Split(new char[] { ',' });
            for (int i = 0; i < arr.Length; i++)
            {
                string t = arr[i].Trim();
                for (int k = 0; k < keys.Length; k++)
                    if (string.Equals(t, keys[k], StringComparison.Ordinal)) return true;
            }
            return false;
        }

        // ===== v1.2.0：映射表加载 =====

        /// <summary>一次表加载的统计（日志与退化成 Accepts 的判据）。</summary>
        private sealed class TableLoad
        {
            internal int Rows;          // 有效行
            internal int EmptyCat;      // cat 列为空（= 不可获得）
            internal int BadCat;        // cat 非法（Normalize 不过）→ 整行跳过
            internal int KitsCat;       // cat = kits → 跳过（套件不参与自动判定）
            internal readonly Dictionary<string, int> Sources = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase);
        }

        /// <summary>
        /// 启动时加载两张分类表（由 StorageNetInit 调用，可重复调用但只生效一次）。
        /// 文件缺失 / 只有表头 / 全行非法 都必须安静退化成纯 Accepts 判定：
        ///   · 0 条 → 只打一条 WARN 说明「表是空的、功能照常」，绝不 Error、绝不抛。
        ///   · 单行出错 → 跳过该行并计入统计，不影响其它行。
        /// 列序固定（UTF-8）：
        ///   mapping: item_name,cn_name,source,cat,confidence,evidence
        ///   manual : item_name,cat,note
        /// </summary>
        internal static void LoadTables(string modPath)
        {
            if (s_tablesLoaded) return;
            s_tablesLoaded = true;
            s_manualCat.Clear();
            s_mappedCat.Clear();

            TableLoad map = LoadCsv(modPath, "1_storage_net_mapping.csv", true, 2, 3, s_mappedCat);
            TableLoad man = LoadCsv(modPath, "1_storage_net_manual.csv", false, -1, 1, s_manualCat);
            MappingRows = map.Rows;
            ManualRows = man.Rows;

            if (map.Rows == 0 && man.Rows == 0)
            {
                SnLog.Warn("分类映射表为空（1_storage_net_mapping.csv / 1_storage_net_manual.csv 只有表头或未找到）"
                    + " —— 分类判定退化成纯 Accepts 兜底，仓库网络功能照常可用");
                return;
            }

            SnLog.Info("分类表已加载：mapping " + map.Rows + " 条（" + Sources(map) + "）"
                + "，manual " + man.Rows + " 条（优先级最高，覆盖映射表）"
                + "；空分类(=无可靠结论) " + (map.EmptyCat + man.EmptyCat) + " 条"
                + "，非法分类跳过 " + (map.BadCat + man.BadCat) + " 条"
                + "，kits 跳过 " + (map.KitsCat + man.KitsCat) + " 条");
            SnLog.Info("分类查询顺序：手动覆盖(" + s_manualCat.Count + ") → 映射表(" + s_mappedCat.Count
                + ") → Accepts 兜底（兜底会打限流 WARN，用来暴露漏网物品）");
        }

        private static string Sources(TableLoad t)
        {
            var sb = new System.Text.StringBuilder();
            string[] order = { "cm", "tags", "ai", "mod", "manual" };
            for (int i = 0; i < order.Length; i++)
            {
                int n;
                if (!t.Sources.TryGetValue(order[i], out n)) n = 0;
                if (sb.Length > 0) sb.Append(',');
                sb.Append(order[i]).Append('=').Append(n);
            }
            return sb.ToString();
        }

        /// <summary>读一张 CSV 表。hasSource=true 时统计 source 列分级（cm/tags/ai/mod/manual）。</summary>
        private static TableLoad LoadCsv(string modPath, string fileName, bool hasSource,
            int sourceCol, int catCol, Dictionary<string, string> into)
        {
            var st = new TableLoad();
            if (string.IsNullOrEmpty(modPath)) return st;
            string path = System.IO.Path.Combine(modPath, "Config\\" + fileName);
            if (!System.IO.File.Exists(path))
            {
                SnLog.Warn("未找到分类表 Config\\" + fileName + "（跳过，不影响功能）");
                return st;
            }
            string[] lines;
            // 必须写成 Split(new char[]{...})：C# 会优先选 .NET Core 才有的 Split(char, StringSplitOptions)
            // 重载（带默认参数优于 params 展开），在只有 .NET Framework 语义的宿主里会 MissingMethodException。
            try { lines = SnCfg.ReadAllTextUtf8(path).Split(new char[] { '\n' }); }
            catch (Exception e)
            {
                SnLog.Warn("读取分类表 " + fileName + " 失败（跳过，不影响功能）：" + e.Message);
                return st;
            }

            for (int i = 0; i < lines.Length; i++)
            {
                string raw = lines[i];
                if (raw == null) continue;
                if (raw.EndsWith("\r", StringComparison.Ordinal)) raw = raw.Substring(0, raw.Length - 1);
                if (raw.Length == 0) continue;
                string trimmed = raw.Trim();
                if (trimmed.Length == 0) continue;
                // 注释行判定：必须是「以 # 开头**且不含逗号**」。
                // 2026-11-03 实测修正：原判定只看首字符 '#'，把真实物品
                // 「#FireKlean牌枪润滑油」（名字以 # 开头）当成注释丢弃，
                // 导致映射表 11790 行只加载 11789 条、该物品无法参与分类路由。
                // 真注释不带 CSV 字段分隔符，故用「有无逗号」区分。
                if (trimmed[0] == '#' && trimmed.IndexOf(',') < 0) continue;
                List<string> cols = SplitCsvLine(raw);
                if (cols.Count == 0) continue;
                string first = cols[0].Trim();
                if (first.Equals("item_name", StringComparison.OrdinalIgnoreCase)) continue;   // 表头
                if (cols.Count <= catCol) { st.BadCat++; continue; }
                string item = first.ToLowerInvariant();
                if (item.Length == 0) { st.BadCat++; continue; }

                string catRaw = cols[catCol].Trim();
                string cat;
                if (catRaw.Length == 0)
                {
                    cat = "";                                            // 空 = 不可获得
                }
                else
                {
                    cat = Normalize(catRaw);                             // 旧别名归一（weapon→weapons 等）
                    if (cat == null) { st.BadCat++; continue; }
                    if (cat == "kits") { st.KitsCat++; continue; }        // 套件不参与自动判定
                }

                if (hasSource && sourceCol >= 0 && sourceCol < cols.Count)
                {
                    string src = cols[sourceCol].Trim().ToLowerInvariant();
                    if (src.Length == 0) src = "?";
                    int n;
                    st.Sources.TryGetValue(src, out n);
                    st.Sources[src] = n + 1;
                }
                if (cat.Length == 0) st.EmptyCat++;
                into[item] = cat;
                st.Rows++;
            }
            return st;
        }

        /// <summary>极简 CSV 行切分：支持双引号包裹与 "" 转义（evidence 列可能自带逗号）。</summary>
        private static List<string> SplitCsvLine(string line)
        {
            var cols = new List<string>(8);
            if (line == null) return cols;
            var sb = new System.Text.StringBuilder();
            bool quoted = false;
            for (int i = 0; i < line.Length; i++)
            {
                char ch = line[i];
                if (quoted)
                {
                    if (ch == '"')
                    {
                        if (i + 1 < line.Length && line[i + 1] == '"') { sb.Append('"'); i++; }
                        else quoted = false;
                    }
                    else sb.Append(ch);
                }
                else if (ch == '"') quoted = true;
                else if (ch == ',') { cols.Add(sb.ToString()); sb.Length = 0; }
                else sb.Append(ch);
            }
            cols.Add(sb.ToString());
            return cols;
        }
    }
}
