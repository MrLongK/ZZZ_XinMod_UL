//  HubStorageNet.cs —— Hub「仓库网络」页签的跨 DLL 桥（v2.3.0 新增）
//  作者：Xinyu莘禹
//  为什么单独一个文件：
//   架构修订后「一切界面收进 Hub」—— XinStorageNet 不再自建搜索窗，它的搜索
//   结果改由 Hub 的「仓库网络」页签渲染。2_Hub.dll 不允许编译期引用
//   1_XinStorageNet.dll（DLL 缺席时 Hub 必须照常启动），所以走反射。
//
//  为什么不像 Hub.cs 里别处那样「用的时候现取 MethodInfo」：
//   这个页签每帧要画 行数 × 5 列的文本 + 两列按钮，现取反射信息一帧就是几百次
//   GetMethod/GetProperty，帧率扛不住。这里一次性绑好并缓存，之后只调 Invoke。
//
//  失败策略：DLL 不在 / 类型改名 / 签名变更 → Available=false，页签画一行
//   「目标未加载」提示，绝不抛异常打断整个面板绘制。
using System;
using System.Reflection;

/// <summary>XinStorageNet.StorageNetApi 的反射缓存。</summary>
internal static class SnHub
{
    /// <summary>Bind() 是否已跑过（无论成功失败都置位，避免每帧重试）。</summary>
    internal static bool Ready;

    /// <summary>Api 是否可用（DLL 已加载且签名匹配）。</summary>
    internal static bool Available;

    private static Type _api;

    // 属性
    private static PropertyInfo _pStatus, _pLast;
    private static PropertyInfo _pRowCount, _pErr, _pNoClaim, _pFilter, _pTagFilter;
    private static PropertyInfo _pChestCount;   // v2.3.25：命中箱子数（按坐标去重，与"行数"区分）

    // 方法
    private static MethodInfo _mRefresh, _mCell, _mInRange, _mCanTake, _mSetTag, _mDumpTag;
    private static MethodInfo _mTagCount, _mTagIdAt, _mTagDisplayAt;
    private static MethodInfo _mTake, _mDump;
    private static MethodInfo _mTakeN, _mSlotCount;   // v2.3.8：按数量取出 / 查源槽堆数量
    private static MethodInfo _mFix;   // v1.1.7 错位纠正

    private const BindingFlags F = BindingFlags.Public | BindingFlags.Static;

    /// <summary>一次性绑定全部成员。可重复调用，第二次起直接返回。</summary>
    internal static void Bind()
    {
        if (Ready) return;
        Ready = true;
        try
        {
            _api = Type.GetType("XinStorageNet.StorageNetApi, XinStorageNet");
            if (_api == null) { Available = false; return; }

            _pStatus   = _api.GetProperty("StatusText", F);
            _pLast     = _api.GetProperty("LastMessage", F);

            _pRowCount = _api.GetProperty("SearchRowCount", F);
            _pChestCount = _api.GetProperty("SearchChestCount", F);   // v2.3.25：旧版 DLL 没有则退回 TagCount
            _pErr      = _api.GetProperty("SearchError", F);
            _pNoClaim  = _api.GetProperty("SearchNoClaim", F);
            _pFilter   = _api.GetProperty("SearchFilter", F);
            _pTagFilter = _api.GetProperty("SearchTagFilter", F);

            _mRefresh   = _api.GetMethod("SearchRefresh", F, null, new[] { typeof(string) }, null);
            _mSetTag    = _api.GetMethod("SetTagFilter", F, null, new[] { typeof(string) }, null);
            _mDumpTag   = _api.GetMethod("DumpTag", F, null, new[] { typeof(string) }, null);
            _mTagCount  = _api.GetMethod("get_TagCount", F, null, Type.EmptyTypes, null);
            _mTagIdAt   = _api.GetMethod("TagIdAt", F, null, new[] { typeof(int) }, null);
            _mTagDisplayAt = _api.GetMethod("TagDisplayAt", F, null, new[] { typeof(int) }, null);
            _mCell      = _api.GetMethod("SearchCell", F, null, new[] { typeof(int), typeof(int) }, null);
            _mInRange   = _api.GetMethod("SearchInRange", F, null, new[] { typeof(int) }, null);
            _mCanTake   = _api.GetMethod("SearchCanTake", F, null, new[] { typeof(int) }, null);


            _mTake      = _api.GetMethod("SearchTake", F, null, new[] { typeof(int) }, null);
            _mTakeN     = _api.GetMethod("SearchTake", F, null, new[] { typeof(int), typeof(int) }, null);
            _mSlotCount = _api.GetMethod("SearchSlotCount", F, null, new[] { typeof(int) }, null);
            _mDump      = _api.GetMethod("Dump", F, null, Type.EmptyTypes, null);

            _mFix       = _api.GetMethod("FixMisplaced", F, null, Type.EmptyTypes, null);

            // 必要成员：状态 + 搜索三件套 + 取出动作（缺了页面能画但按钮是哑弹）。
            // TakeN / SlotCount 不列入：旧版 XinStorageNet 本来就没有，按整槽降级是设计好的。
            Available = _pStatus != null && _pRowCount != null
                     && _mRefresh != null && _mCell != null && _mInRange != null
                     && _mTake != null;
            LogBindOnce();
        }
        catch (Exception)
        {
            Available = false;
        }
    }

    private static bool _bindLogged;

    /// <summary>绑定结果留痕（一次性）：全成员 1/0 一行 INFO；有缺项再 WARN 点名。</summary>
    private static void LogBindOnce()
    {
        if (_bindLogged) return;
        _bindLogged = true;
        UnityEngine.Debug.Log(string.Format(
            "SnHub 绑定：Refresh={0} RowCount={1} Cell={2} InRange={3} CanTake={4} Take={5} TakeN={6} SlotCount={7}",
            _mRefresh != null ? 1 : 0, _pRowCount != null ? 1 : 0, _mCell != null ? 1 : 0,
            _mInRange != null ? 1 : 0, _mCanTake != null ? 1 : 0,
            _mTake != null ? 1 : 0, _mTakeN != null ? 1 : 0, _mSlotCount != null ? 1 : 0));
        string miss = "";
        if (_mTake == null) miss += " Take";
        if (_mTakeN == null) miss += " TakeN";
        if (_mSlotCount == null) miss += " SlotCount";
        if (miss.Length > 0)
            UnityEngine.Debug.LogWarning("SnHub 缺反射成员：" + miss + " —— 对应按钮会如实报错，不再假装成功");
    }

    // 调用辅助（全部吞异常，返回安全默认值）

    internal static string Str(PropertyInfo p)
    {
        try { return (p == null) ? "" : ((p.GetValue(null, null) as string) ?? ""); }
        catch { return ""; }
    }

    internal static int Int(PropertyInfo p)
    {
        try
        {
            if (p == null) return 0;
            object v = p.GetValue(null, null);
            return (v is int) ? (int)v : 0;
        }
        catch { return 0; }
    }

    internal static bool Bool(PropertyInfo p)
    {
        try
        {
            if (p == null) return false;
            object v = p.GetValue(null, null);
            return (v is bool) && (bool)v;
        }
        catch { return false; }
    }

    internal static int CallInt(MethodInfo m, params object[] args)
    {
        try
        {
            if (m == null) return 0;
            object v = m.Invoke(null, args);
            return (v is int) ? (int)v : 0;
        }
        catch { return 0; }
    }

    internal static string CallStr(MethodInfo m, params object[] args)
    {
        try { return (m == null) ? "" : ((m.Invoke(null, args) as string) ?? ""); }
        catch { return ""; }
    }

    /// <summary>
    /// 会失败的动作调用：把「没绑上 / 抛异常」与「真的成功」区分开。
    /// 为什么必须区分：原先 CallStr 一律返回 ""，Hub 侧把空串当成功 ⇒ 一根针没点出来也显示「已定位」。
    /// why 只给一句短话（≤12 字），可直接贴到面板上。
    /// </summary>
    internal static bool CallStrOrFail(MethodInfo m, out string result, out string why, params object[] args)
    {
        result = "";
        if (m == null) { why = "API 未绑定"; return false; }
        try
        {
            object v = m.Invoke(null, args);
            result = (v as string) ?? "";
            why = null;
            return true;
        }
        catch (Exception e)
        {
            why = ShortWhy(e);
            return false;
        }
    }

    private static string ShortWhy(Exception e)
    {
        string msg = "";
        try { msg = e.GetBaseException().Message; }
        catch (Exception) { }
        if (string.IsNullOrEmpty(msg)) msg = "调用异常";
        return (msg.Length > 12) ? msg.Substring(0, 12) : msg;
    }

    internal static bool CallBool(MethodInfo m, params object[] args)
    {
        try
        {
            if (m == null) return false;
            object v = m.Invoke(null, args);
            return (v is bool) && (bool)v;
        }
        catch { return false; }
    }

    internal static void Call(MethodInfo m, params object[] args)
    {
        try { if (m != null) m.Invoke(null, args); }
        catch { }
    }

    // 语义化快捷入口

    internal static string StatusText   { get { return Str(_pStatus); } }
    internal static string LastMessage  { get { return Str(_pLast); } }

    internal static int    RowCount     { get { return Int(_pRowCount); } }

    /// <summary>
    /// 当前筛选结果命中的**箱子数**（按坐标去重）。v2.3.25 新增。
    /// RowCount 是物品行数（525 行 ≠ 525 个箱子），拿它播报"命中 N 箱"会把 19 说成 525。
    /// 旧版 XinStorageNet 没有该成员时退回网络挂签箱总数（TagCount），不会显示 0。
    /// </summary>
    internal static int    SearchChestCount
    {
        get
        {
            if (_pChestCount != null)
            {
                try { return Int(_pChestCount); } catch { }
            }
            return TagCount;
        }
    }
    internal static string SearchError  { get { return Str(_pErr); } }
    internal static bool   NoClaim      { get { return Bool(_pNoClaim); } }
    internal static string Filter       { get { return Str(_pFilter); } }
    internal static string TagFilter    { get { return Str(_pTagFilter); } }

    internal static void   SetTagFilter(string tagId) { Call(_mSetTag, tagId); }
    internal static void   DumpTag(string tagId)     { Call(_mDumpTag, tagId); }

    // v2.3.13.3：有副作用的动作一律走 OrFail —— 绑定缺失/调用异常必须能报到面板上
    internal static bool SetTagOrFail(string tagId, out string msg, out string why) { return CallStrOrFail(_mSetTag, out msg, out why, tagId); }
    internal static bool DumpTagOrFail(string tagId, out string msg, out string why) { return CallStrOrFail(_mDumpTag, out msg, out why, tagId); }
    internal static bool TakeOrFail(int row, out string msg, out string why) { return CallStrOrFail(_mTake, out msg, out why, row); }

    internal static bool TakeNOrFail(int row, int count, out string msg, out string why)
    {
        if (_mTakeN != null) return CallStrOrFail(_mTakeN, out msg, out why, row, count);
        return CallStrOrFail(_mTake, out msg, out why, row);   // 旧 DLL：退回整槽
    }
    internal static void   FixMisplaced()            { Call(_mFix); }
    internal static int    TagCount                 { get { return CallInt(_mTagCount); } }
    internal static string TagIdAt(int i)           { return CallStr(_mTagIdAt, i); }
    internal static string TagDisplayAt(int i)      { return CallStr(_mTagDisplayAt, i); }
    internal static int    Refresh(string filter)   { return CallInt(_mRefresh, filter); }
    internal static string Cell(int row, int col)   { return CallStr(_mCell, row, col); }
    internal static bool   InRange(int row)         { return CallBool(_mInRange, row); }
    internal static bool   CanTake(int row)         { return CallBool(_mCanTake, row); }

    internal static string Take(int row)            { return CallStr(_mTake, row); }

    // v2.3.9：按数量取出的两个反射成员是否都绑上了。旧版 XinStorageNet（v1.1.31 及以前）
    // 没有 SearchSlotCount / SearchTake(int,int)：Hub 据此直接退回整组取出，
    // 而不是弹一个"上限未知、填几件都没意义"的数量小窗。
    internal static bool HasCountTake { get { return _mTakeN != null && _mSlotCount != null; } }

    // v2.3.8：按数量取出（count <= 0 时整槽取）。新 API 缺失时退回整组取出旧路径。
    internal static string TakeN(int row, int count)
    {
        if (_mTakeN != null) return CallStr(_mTakeN, row, count);
        return CallStr(_mTake, row);
    }

    // v2.3.8：该行源槽当前堆数量；API 缺失返回 0（档位里动态档不可用）。
    internal static int SlotCount(int row)          { return CallInt(_mSlotCount, row); }

    internal static void Dump()       { Call(_mDump); }

    // ===== v2.3.22：分类字体颜色 =====
    // 直接反射 XinStorageNet 里【箱子准星标签同款】的 XinStorageNet.TagColorTable.Of(string)（返回
    // Color32，CrosshairTagHud 画箱子标签时调的就是它）。这样 Hub 分类树的每一类颜色与世界里
    // 该类箱子标签严格同源，且不需要 Hub 编译期引用 XinStorageNet，也不需要在 Hub 里另维护一份
    // 色表（两处分头维护迟早跑偏）。颜色随【当前实际加载的那一版 1_XinStorageNet.dll】走 ——
    // 是哪版分类集就取哪版的颜色，旧版没有此方法 / DLL 缺席 / id 为空 → 返回 null（Hub 回退默认
    // 浅色），任何情况都不抛。
    private static MethodInfo _mTagColor;
    private static bool _tagColorTried;

    internal static UnityEngine.Color32? TagColor(string tagId)
    {
        if (!_tagColorTried)
        {
            _tagColorTried = true;
            try
            {
                Type tct = Type.GetType("XinStorageNet.TagColorTable, XinStorageNet");
                if (tct != null)
                {
                    _mTagColor = tct.GetMethod("Of",
                        BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Static,
                        null, new[] { typeof(string) }, null);
                }
            }
            catch { _mTagColor = null; }
        }
        if (_mTagColor == null || string.IsNullOrEmpty(tagId)) return null;
        try
        {
            object v = _mTagColor.Invoke(null, new object[] { tagId });
            if (v is UnityEngine.Color32) return (UnityEngine.Color32)v;
        }
        catch { }
        return null;
    }
}
