using System;
using System.Collections.Generic;

namespace XinStorageNet
{
    /// <summary>
    /// 给 Hub 控制中心反射调用的公开门面。
    ///
    /// 为什么单独开一个 public 类：2_Hub.dll 不允许编译期引用 1_XinStorageNet.dll ——
    /// 本 DLL 缺失或编译失败时 Hub 必须照常启动（这是本模组「Hub 控其它功能 DLL」的统一姿势，
    /// 见 Hub.cs 里的 EnsureBankApi）。
    /// 所以 Hub 侧走 Type.GetType("XinStorageNet.StorageNetApi, XinStorageNet") +
    /// BindingFlags.Public | BindingFlags.Static，这里的成员**必须**是 public static。
    ///
    /// 这里的每个方法都自己 try/catch：Hub 面板在 OnGUI 里调用，抛出会把整个面板绘制中断。
    /// </summary>
    public static class StorageNetApi
    {
        /// <summary>DLL 是否已就绪（配置文件读到 + 初始化完成）。</summary>
        public static bool Available
        {
            get
            {
                try { return SnCfg.Loaded; }
                catch { return false; }
            }
        }

        /// <summary>一行状态摘要，直接画在 Hub 页签里。</summary>
        public static string StatusText
        {
            get
            {
                try
                {
                    if (!SnCfg.Loaded) return "配置未加载（下面日志里搜 看原因）";

                    int tagged = 0;
                    try { tagged = ChestTagRegistry.SnapshotPositions().Count; }
                    catch { }

                    World w = (GameManager.Instance != null) ? GameManager.Instance.World : null;
                    EntityPlayerLocal p = (w != null) ? w.GetPrimaryPlayer() : null;
                    if (p == null) return "已贴标签的箱子 " + tagged + " 个 · 还没进入游戏";

                    ZoneContext ctx = ClaimZone.Build(w, p);
                    if (ctx == null || ctx.Own.Count == 0)
                    {
                        return "已贴标签的箱子 " + tagged + " 个 · 没找到你自己的领地（网络不可用）";
                    }

                    bool inZone = ClaimZone.PlayerInZone(w, ctx, p);
                    return "已贴标签的箱子 " + tagged + " 个 · "
                         + (inZone ? "你在自己领地内" : "你在领地外")
                         + "（范围 " + ctx.Half + " 格）";
                }
                catch (Exception e)
                {
                    return "状态读取失败：" + e.Message;
                }
            }
        }

        /// <summary>
        /// 上一次一键归类的结果文案。纯客户端模式下归类结果直接写日志，UI 侧恒为空，
        /// Hub 的 SnHub.LastMessage 反射调用因此安全返回空串（它内部已判空跳过显示）。
        /// </summary>
        public static string LastMessage
        {
            get { return ""; }
        }

        /// <summary>一键归类（与 LeftAlt+D 热键同一条路径，服务端权威执行）。</summary>
        public static void Dump()
        {
            try { StorageNetShell.RequestDump(); }
            catch (Exception e) { SnLog.Err("Hub 调 Dump 失败：" + e.Message); }
        }

        /// <summary>
        /// v1.1.1：只把背包里属于该分类的物品倒进对应箱子（Hub「放入该类」用）。
        /// 与 Dump() 的区别：跳过「补残堆」阶段，且只处理该分类的物品，其余原样留在背包。
        /// </summary>
        public static void DumpTag(string tagId)
        {
            try
            {
                if (!SnCfg.Loaded) return;

                // v1.1.11：单机/主机本地直接执行
                if (SnLocal.Ready)
                {
                    DumpResult r = DumpService.Dump(SnLocal.World(), SnLocal.Player(),
                        string.IsNullOrEmpty(tagId) ? null : tagId);
                    if (r != null)
                    {
                        if (r.Throttled) SnLog.Info("本地归类：节流中，已忽略");
                        else if (r.NoClaim) SnLog.Info("本地归类：没找到你自己的领地");
                        else if (r.OutOfZone) SnLog.Info("本地归类：不在自己领地内");
                        else if (!string.IsNullOrEmpty(r.Error)) SnLog.Err("本地归类失败：" + r.Error);
                    }
                    return;
                }

                SnLog.Info("已发送归类请求：" + (string.IsNullOrEmpty(tagId) ? "全部" : tagId));
            }
            catch (Exception e) { SnLog.Err("Hub 调 DumpTag 失败：" + e.Message); }
        }

        // v2.3.0 架构修订：原 ToggleSearch()（开关自带搜索窗）已删除。
        // 搜索 UI 现在就是 Hub 控制中心的「仓库网络」页签，那里通过本类的
        // SearchRefresh / SearchCell / SearchTake 直接取数据。

        /// <summary>
        /// v1.1.7：放错纠正 —— 把放错箱子的物品转移到符合其标签的最近箱子。
        /// 只是发意图包，真正的扫描与搬运在服务端 TagFixService 里做。
        /// </summary>
        public static void FixMisplaced()
        {
            try
            {
                if (!SnCfg.Loaded) return;

                // v1.1.11：单机/主机本地直接执行
                if (SnLocal.Ready)
                {
                    FixResult fr = TagFixService.FixMisplaced(SnLocal.World(), SnLocal.Player());
                    if (fr != null)
                    {
                        if (fr.Throttled) SnLog.Info("纠正放错：节流中，已忽略");
                        else if (fr.NoClaim) SnLog.Info("纠正放错：没找到你自己的领地");
                        else if (fr.OutOfZone) SnLog.Info("纠正放错：不在自己领地内");
                        else if (!string.IsNullOrEmpty(fr.Error)) SnLog.Err("纠正放错失败：" + fr.Error);
                    }
                    return;
                }

                SnLog.Info("已发送纠正放错请求（远端权威）");
            }
            catch (Exception e) { SnLog.Err("Hub 调 FixMisplaced 失败：" + e.Message); }
        }

        /// <summary>关闭本模组所有窗口（标签选择器）。</summary>
        public static void CloseWindows()
        {
            try { StorageNetShell.CloseWindows(); }
            catch (Exception e) { SnLog.Err("Hub 调 CloseWindows 失败：" + e.Message); }
        }

        // Hub「仓库网络」页签用的搜索接口
        //
        // 为什么拆成这么多个小方法：Hub 是 IMGUI、跨 DLL 只能反射调 public static 成员，
        // 而 SearchRow 是 internal 类型不能出现在公开签名里。所以把一行压成若干 string/int，
        // Hub 侧按列取。结果缓存在 _apiRows，Hub 每帧只读缓存，不重复扫世界。
        //
        // 生命周期：Hub 页签打开时调一次 SearchRefresh()，之后 SearchCell() 只读。
        // 过滤器文本变化或点「刷新」才重扫。

        private static List<SearchRow> _apiRows = new List<SearchRow>();
        private static string _apiFilter = "";
        private static string _apiTagFilter = "";   // v1.1.0：按收纳分类过滤（空 = 全部）
        private static string _apiError = "";
        private static bool _apiNoClaim;

        /// <summary>上一次 SearchRefresh 的错误文案（空 = 正常）。</summary>
        /// <summary>
        /// 当前筛选结果**命中的箱子数**（按箱子坐标去重）。
        /// v2.3.25 新增：SearchRowCount 是**物品行数**（同一种物品聚成一行），
        /// 把它当"箱子数"播报，会把 19 个箱子说成 525 个 —— 行数 ≠ 箱子数。
        /// 这里按 SearchRow.Pos 逐个比对去重，得到真实命中的箱子数量。
        /// </summary>
        public static int SearchChestCount
        {
            get
            {
                try
                {
                    if (_apiRows == null || _apiRows.Count == 0) return 0;
                    int n = 0;
                    for (int i = 0; i < _apiRows.Count; i++)
                    {
                        SearchRow r = _apiRows[i];
                        if (r == null) continue;
                        bool dup = false;
                        for (int j = 0; j < i; j++)
                        {
                            SearchRow q = _apiRows[j];
                            if (q == null) continue;
                            if (q.Pos.x == r.Pos.x && q.Pos.y == r.Pos.y && q.Pos.z == r.Pos.z)
                            {
                                dup = true;
                                break;
                            }
                        }
                        if (!dup) n++;
                    }
                    return n;
                }
                catch { return 0; }
            }
        }

        public static string SearchError { get { return _apiError ?? ""; } }

        /// <summary>上一次搜索是否因「没有任何土地征用块」而失败。</summary>
        public static bool SearchNoClaim { get { return _apiNoClaim; } }

        /// <summary>当前缓存的匹配行数。</summary>
        public static int SearchRowCount
        {
            get
            {
                try { return _apiRows.Count; }
                catch { return 0; }
            }
        }

        /// <summary>上一次搜索用的过滤词（Hub 用来判断要不要重扫）。</summary>
        public static string SearchFilter { get { return _apiFilter ?? ""; } }

        /// <summary>重新扫描一次，返回匹配行数。filter 为空 = 不过滤。</summary>
        public static int SearchRefresh(string filter)
        {
            try
            {
                _apiFilter = filter ?? "";
                _apiError = "";
                _apiNoClaim = false;
                _apiRows = new List<SearchRow>();

                World w = (GameManager.Instance != null) ? GameManager.Instance.World : null;
                if (w == null) { _apiError = "未进入世界"; return 0; }
                EntityPlayerLocal p = w.GetPrimaryPlayer();
                if (p == null) { _apiError = "未进入世界"; return 0; }

                bool noClaim;
                // v1.1.0：带上分类过滤（为空则只按物品名过滤，行为与之前完全一致）
                List<SearchRow> rows = SearchService.Search(w, p, _apiFilter, _apiTagFilter, out noClaim);
                _apiNoClaim = noClaim;
                if (noClaim) { _apiError = "未找到土地征用块（网络不可用）"; return 0; }
                if (rows != null) _apiRows = rows;
                return _apiRows.Count;
            }
            catch (Exception e)
            {
                _apiError = "搜索失败：" + e.Message;
                SnLog.Err("Hub 搜索失败：" + e.Message);
                return 0;
            }
        }

        /// <summary>
        /// 当前按收纳分类过滤的标签 id（空 = 不过滤）。
        /// v1.1.0 新增：Hub 那行分类按钮点一下调 SetTagFilter，随后刷新即可只显示该类箱子 ——
        /// 这是「随时读取某类物品并拿取」的入口，过滤后列表每行仍是箱子，行内「取出」直接拿该类物品。
        /// </summary>
        public static string SearchTagFilter { get { return _apiTagFilter ?? ""; } }

        /// <summary>设置分类过滤（传空串 = 取消过滤）。</summary>
        public static void SetTagFilter(string tagId)
        {
            string v = string.IsNullOrEmpty(tagId) ? "" : tagId.Trim();
            if (_apiTagFilter == v) return;
            _apiTagFilter = v;
            _apiRows = new List<SearchRow>();   // 清缓存，让 Hub 下次绘制重扫
            SnLog.Info("Hub 分类过滤：" + (v.Length == 0 ? "全部" : v));
        }

        /// <summary>
        /// 分类清单长度（不含「禁用」——那是清除贴标签的控制项，不是收纳分类）。
        /// Hub 侧靠这三个方法画分类过滤按钮，**不在 Hub 里硬编码清单**，
        /// 免得两处清单不同步（这也守住了「分类只准用原生 ItemTags」那条决策）。
        /// </summary>
        public static int TagCount { get { return TagCatalog.All.Length; } }

        /// <summary>第 i 个分类的 id（顺序同 TagCatalog.All）。</summary>
        public static string TagIdAt(int i)
        {
            SnTagDef d = TagCatalog.At(i);
            return d == null ? "" : d.Id;
        }

        /// <summary>第 i 个分类的显示名（走 Localization，缺键回退内置中文）。</summary>
        public static string TagDisplayAt(int i)
        {
            SnTagDef d = TagCatalog.At(i);
            return d == null ? "" : d.Display;
        }

        /// <summary>取第 i 行第 col 列的文本。col：0 名称 / 1 标签 / 2 距离 / 3 数量 / 4 状态。</summary>
        public static string SearchCell(int i, int col)
        {
            try
            {
                if (i < 0 || i >= _apiRows.Count) return "";
                SearchRow r = _apiRows[i];
                switch (col)
                {
                    case 0:
                        {
                            // v1.1.1：一行 = 一个物品（不再压成「样本名 +N」）
                            string n = r.SampleName ?? "?";
                            if (r.ChestCount > 1) n += "  @" + r.ChestCount + "箱";
                            // 放错箱子的物品打星号并标注 —— 玩家一眼能看出哪些该点「错误纠正」
                            if (IsMisplaced(r)) n = "* " + n + "  不属于此容器";
                            return n;
                        }
                    case 1: return (r.Tag != null) ? r.Tag.Display : "?";
                    case 2: return ((int)r.Distance) + "m";
                    case 3: return "x" + r.MatchCount;
                    case 4:
                        if (!r.InRange) return "超出领地范围";
                        if (!r.Loaded) return "未加载";
                        if (r.Locked && !r.Accessible) return "已锁定";
                        // v1.3.6：部分箱可开时**只在末尾**追加「（M/N 箱可开）」，四个词开头不动
                        //（Hub 侧图标按前缀判词，契约不变）。
                        if (r.Accessible && r.OpenableChests > 0 && r.OpenableChests < r.ChestCount)
                            return "可用（" + r.OpenableChests + "/" + r.ChestCount + " 箱可开）";
                        return "可用";
                    default: return "";
                }
            }
            catch { return ""; }
        }

        /// <summary>
        /// 这一行的物品是不是放错了箱子：箱子的分类与物品应属分类不一致。
        /// 未贴标签的箱子一律不算错（无分类可比；v1.2.20 起它不再承接倾倒/纠错的物品）。
        /// </summary>
        private static bool IsMisplaced(SearchRow r)
        {
            try
            {
                if (r == null || string.IsNullOrEmpty(r.TagId)) return false;
                ItemClass ic = ItemClass.GetForId(r.ItemType);
                return !TagCatalog.Accepts(r.TagId, ic);
            }
            catch { return false; }
        }

        /// <summary>第 i 行是否在领地内（范围外只显示、不可操作）。</summary>
        public static bool SearchInRange(int i)
        {
            try { return i >= 0 && i < _apiRows.Count && _apiRows[i].InRange; }
            catch { return false; }
        }

        /// <summary>
        /// 第 i 行是否可取出。v1.3.6：改为「存在任一可访问候选槽」——
        /// 不再看最近那一个槽（最近箱锁着也照样能从别的箱取）。
        /// </summary>
        public static bool SearchCanTake(int i)
        {
            try
            {
                if (i < 0 || i >= _apiRows.Count) return false;
                SearchRow r = _apiRows[i];
                return r.InRange && r.Loaded && r.Accessible;
            }
            catch { return false; }
        }

        /// <summary>
        /// v1.3.6：第 i 行的**可取总量**（= 所有可访问候选槽的堆数量之和），作为数量选择上限。
        /// 旧语义是「最近那一箱单槽的堆数量」，跨箱凑数取出后不再是上限。
        /// </summary>
        public static int SearchSlotCount(int i)
        {
            try
            {
                if (i < 0 || i >= _apiRows.Count) return 0;
                return SearchService.TotalAccessible(_apiRows[i]);
            }
            catch { return 0; }
        }

        /// <summary>取该行全部可取量（旧接口，等价于 SearchTake(i, 0)；v1.3.6 起跨箱）。成功返回空串，否则返回提示文案。</summary>
        public static string SearchTake(int i)
        {
            return SearchTake(i, 0);
        }

        /// <summary>
        /// 从第 i 行取出物品到背包。**v1.3.6 起跨箱凑数**：
        /// count &lt;= 0 = 取该行全部可取量（多个箱子按距离由近到远依次取）；
        /// count &gt; 0 = 跨箱凑够 count 件为止。
        /// 返回：凑够 → 空串；可取出量不够 →「该物品可取出量不足（实取 N 件）」；
        /// 背包放不下 →「背包空间不足，仅取出 N 件」（剩余留在箱内）。
        /// </summary>
        public static string SearchTake(int i, int count)
        {
            try
            {
                if (i < 0 || i >= _apiRows.Count) return "行号越界";
                SearchRow r = _apiRows[i];
                if (!r.InRange) return "超出领地范围";
                if (!r.Loaded) return "箱子未加载";
                // v1.3.6：有任一可访问候选槽才算有货可取
                if (!r.Accessible || SearchService.TotalAccessible(r) <= 0) return "该箱没有可取的槽";

                // v1.3.6：count <= 0 = 取该行全部可取量；count > 0 = 跨箱凑够 count 为止
                int want = (count > 0) ? count : 0;

                // v1.1.11：单机/主机本地直接取出（不再发包）
                if (SnLocal.Ready)
                {
                    int moved = 0, chests = 0;
                    bool bagFull = false;
                    SearchService.WithdrawResult wr = SearchService.TakeAcross(
                        SnLocal.World(), SnLocal.Player(), r, want, out moved, out chests, out bagFull);

                    if (moved > 0)
                    {
                        // 背包满：沿用旧文案；不够数：报实取件数；凑够：空串
                        if (bagFull) return "背包空间不足，仅取出 " + moved + " 件";
                        if (want > 0 && moved < want) return "该物品可取出量不足（实取 " + moved + " 件）";
                        return "";
                    }
                    switch (wr)
                    {
                        case SearchService.WithdrawResult.NoClaim: return "未找到土地征用块";
                        case SearchService.WithdrawResult.OutOfZone: return "超出领地范围";
                        case SearchService.WithdrawResult.NoChest: return "箱子不存在";
                        case SearchService.WithdrawResult.Locked: return "箱子已锁定，无权取出";
                        case SearchService.WithdrawResult.BadSlot: return "槽位无效";
                        case SearchService.WithdrawResult.Empty: return "该槽已空";
                        case SearchService.WithdrawResult.BagFull: return "背包已满";
                        case SearchService.WithdrawResult.Ok: return "该箱没有可取的槽";
                        default: return "取出失败";
                    }
                }

                return "";
            }
            catch (Exception e) { return "取出失败：" + e.Message; }
        }
    }
}
